using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CashFood.Application.Entregas;
using CashFood.Application.Privacidade;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Refit;

namespace CashFood.Infrastructure.Entregas;

public sealed class EntregaOpcoes
{
    public const string Secao = "Entregas";
    [Required] public string CepUrl { get; set; } = "https://cep.awesomeapi.com.br";
    /// <summary>Depois deste prazo, a entrega concluída perde nome, telefone, endereço e ponto no mapa.</summary>
    [Range(1, 1825)] public int DiasDeEndereco { get; set; } = 180;
    /// <summary>Turno esquecido aberto é encerrado depois deste tempo, para não rastrear fora do trabalho.</summary>
    [Range(1, 48)] public int HorasDeTurno { get; set; } = 16;
}

/// <summary>AwesomeAPI: CEP com a coordenada da rua. Só o CEP é enviado, sem dado do cliente.</summary>
public interface ICepApi
{
    [Get("/json/{cep}")] Task<IApiResponse<CepResposta>> ObterAsync(string cep, CancellationToken ct);
}

public sealed record CepResposta(
    [property: JsonPropertyName("cep")] string? Cep, [property: JsonPropertyName("address")] string? Endereco, [property: JsonPropertyName("district")] string? Bairro,
    [property: JsonPropertyName("city")] string? Cidade, [property: JsonPropertyName("state")] string? Uf, [property: JsonPropertyName("lat")] string? Latitude,
    [property: JsonPropertyName("lng")] string? Longitude);

public sealed class ConsultaCep(ICepApi api, ILogger<ConsultaCep> log) : IConsultaCep
{
    public async Task<EnderecoCep?> BuscarAsync(string cep, CancellationToken ct)
    {
        try
        {
            using var r = await api.ObterAsync(cep, ct);
            if (r is { IsSuccessStatusCode: true, Content: { } c })
                return new EnderecoCep(cep, c.Endereco, c.Bairro, c.Cidade, c.Uf, Numero(c.Latitude), Numero(c.Longitude));
            if (r.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.BadRequest)) log.LogWarning(r.Error, "Consulta de CEP respondeu {Status}", r.StatusCode);
        }
        // O pedido não pode parar porque um serviço de terceiros caiu.
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Consulta de CEP indisponível: {Motivo}", e.Message);
        }
        return null;
    }

    private static decimal? Numero(string? texto) => decimal.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v != 0 ? Math.Round(v, 6) : null;
}

/// <summary>Encerra turnos esquecidos, apaga a localização de quem saiu e anonimiza entregas com prazo vencido.</summary>
public sealed class LimpezaRastreamento(IServiceScopeFactory escopos, IOptions<EntregaOpcoes> opcoes, ILogger<LimpezaRastreamento> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var relogio = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                var turnos = await escopo.ServiceProvider.GetRequiredService<IEntregadorRepository>().EncerrarEsquecidosAsync(opcoes.Value.HorasDeTurno, ct);
                var privacidade = escopo.ServiceProvider.GetRequiredService<IPrivacidadeRepository>();
                var entregas = await privacidade.AnonimizarEntregasAntigasAsync(ct);
                if (entregas > 0) await privacidade.RegistrarAsync(OperacaoPrivacidade.PRAZO_VENCIDO, null, entregas, ct);
                if (turnos + entregas > 0) log.LogInformation("{Turnos} turnos esquecidos encerrados e {Entregas} entregas antigas anonimizadas", turnos, entregas);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogError(e, "Falha na limpeza do rastreamento");
            }
        } while (await relogio.WaitForNextTickAsync(ct));
    }
}

public static class EntregasExtensoes
{
    public const string ClienteCep = "cep";

    public static IServiceCollection AddEntregas(this IServiceCollection services, Microsoft.Extensions.Configuration.IConfiguration configuracao)
    {
        services.AddOptions<EntregaOpcoes>().Bind(configuracao.GetSection(EntregaOpcoes.Secao)).ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped<IEntregaRepository, Repositorios.EntregaRepository>();
        services.AddScoped<IEntregadorRepository, Repositorios.EntregadorRepository>();
        services.AddScoped<Application.Relatorios.IIndicadoresEntregaRepository, Repositorios.IndicadoresEntregaRepository>();
        services.AddScoped<IPrivacidadeRepository, Repositorios.PrivacidadeRepository>();
        services.AddScoped<IConsultaCep, ConsultaCep>();
        services.AddRefitGeneratedClient<ICepApi>(new RefitSettings(new SystemTextJsonContentSerializer(new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() })), ClienteCep)
            .ConfigureHttpClient((sp, c) => { c.BaseAddress = new Uri(sp.GetRequiredService<IOptions<EntregaOpcoes>>().Value.CepUrl); c.Timeout = TimeSpan.FromSeconds(10); })
            .AddStandardResilienceHandler().Configure(o =>
            {
                o.Retry.MaxRetryAttempts = 1;
                o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
                o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(8);
            });
        services.AddHostedService<LimpezaRastreamento>();
        return services;
    }
}
