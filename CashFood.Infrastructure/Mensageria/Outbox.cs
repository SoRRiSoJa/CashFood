using System.Text.Json;
using CashFood.Application.Cozinha;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CashFood.Infrastructure.Mensageria;

public sealed class Outbox(SessaoDb db) : IOutbox
{
    public Task PublicarAsync<T>(T evento, CancellationToken ct) where T : IEvento => db.ExecutarAsync(
        "insert into outbox_mensagem (id, tipo, conteudo) values (@id, @tipo, @conteudo::jsonb)",
        new { id = Guid.CreateVersion7(), tipo = typeof(T).Name, conteudo = JsonSerializer.Serialize(evento) }, ct);
}

public sealed class Idempotencia(SessaoDb db) : IIdempotencia
{
    public async Task<bool> RegistrarAsync(Guid chave, string operacao, CancellationToken ct) => await db.ExecutarAsync(
        "insert into chave_idempotencia (chave, operacao) values (@chave, @operacao) on conflict do nothing", new { chave, operacao }, ct) == 1;
}

/// <summary>
/// Entrega as mensagens do outbox. Cada uma roda em transação própria, junto com o registro no inbox:
/// ou o efeito e a marca de processada são gravados, ou nenhum dos dois. Falha volta à fila com espera crescente.
/// </summary>
public sealed class ProcessadorOutbox(IServiceScopeFactory escopos, ILogger<ProcessadorOutbox> log) : BackgroundService
{
    private const int MaximoTentativas = 10;
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(1);

    // Lista explícita: o nome gravado no banco nunca vira um tipo arbitrário.
    private static readonly Dictionary<string, Type> Eventos = new() { [nameof(CustoProdutoAlterado)] = typeof(CustoProdutoAlterado) };

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                while (await ProcessarProximaAsync(ct)) { }
                await Task.Delay(Intervalo, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception e)
            {
                log.LogError(e, "Falha ao ler o outbox");
                await Task.Delay(TimeSpan.FromSeconds(10), ct).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private async Task<bool> ProcessarProximaAsync(CancellationToken ct)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<SessaoDb>();
        await db.IniciarAsync(ct);
        var mensagem = await db.ObterAsync<Mensagem>("""
            select id, tipo, conteudo::text as conteudo, tentativas from outbox_mensagem
             where processado_em is null and tentativas < @MaximoTentativas and proxima_tentativa <= now()
             order by proxima_tentativa limit 1 for update skip locked
            """, new { MaximoTentativas }, ct);
        if (mensagem is null) return false;

        try
        {
            if (!Eventos.TryGetValue(mensagem.Tipo, out var tipo)) throw new InvalidOperationException($"Evento desconhecido: {mensagem.Tipo}");
            var nova = await db.ExecutarAsync("insert into inbox_mensagem (mensagem_id, consumidor) values (@Id, @Tipo) on conflict do nothing", mensagem, ct) == 1;
            if (nova)
            {
                var evento = (INotification)JsonSerializer.Deserialize(mensagem.Conteudo, tipo)!;
                await escopo.ServiceProvider.GetRequiredService<IPublisher>().Publish(evento, ct);
            }
            await db.ExecutarAsync("update outbox_mensagem set processado_em = now(), ultimo_erro = null where id = @Id", mensagem, ct);
            await db.ConfirmarAsync(ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            await db.DesfazerAsync();
            log.LogError(e, "Falha na mensagem {Mensagem} ({Tipo}), tentativa {Tentativa}", mensagem.Id, mensagem.Tipo, mensagem.Tentativas + 1);
            await db.ExecutarAsync("""
                update outbox_mensagem set tentativas = tentativas + 1, ultimo_erro = left(@erro, 1000),
                       proxima_tentativa = now() + make_interval(secs => power(2, least(tentativas + 1, 10)))
                 where id = @Id
                """, new { mensagem.Id, erro = e.Message }, ct);
        }
        return true;
    }

    private sealed class Mensagem
    {
        public Guid Id { get; init; }
        public string Tipo { get; init; } = "";
        public string Conteudo { get; init; } = "";
        public int Tentativas { get; init; }
    }
}
