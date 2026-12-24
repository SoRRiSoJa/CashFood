using Microsoft.Extensions.Logging;

namespace CashFood.Application.Comum;

public sealed class ValidacaoBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validadores)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : IResultado<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var falhas = validadores
            .Select(v => v.Validate(request))
            .SelectMany(r => r.Errors)
            .GroupBy(e => e.PropertyName, e => e.ErrorMessage)
            .ToDictionary(g => g.Key, g => g.Distinct().ToArray());
        return falhas.Count > 0 ? TResponse.Falhar(Erro.Validacao(falhas)) : await next(ct);
    }
}

public sealed class TransacaoBehavior<TRequest, TResponse>(
    IUnidadeDeTrabalho unidade, IIdempotencia idempotencia, ILogger<TransacaoBehavior<TRequest, TResponse>> log)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ITransacional
    where TResponse : IResultado<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var operacao = typeof(TRequest).Name;
        await unidade.IniciarAsync(ct);
        try
        {
            if (request is IIdempotente { ChaveIdempotencia: { } chave } && !await idempotencia.RegistrarAsync(chave, operacao, ct))
            {
                await unidade.DesfazerAsync();
                return TResponse.Falhar(Erro.Conflito("operacao_repetida", "Esta operação já foi registrada."));
            }

            var resposta = await next(ct);
            if (resposta.Sucesso)
            {
                await unidade.ConfirmarAsync(ct);
                log.LogInformation("{Operacao} concluída", operacao);
            }
            else
            {
                await unidade.DesfazerAsync();
            }
            return resposta;
        }
        catch
        {
            await unidade.DesfazerAsync();
            throw;
        }
    }
}
