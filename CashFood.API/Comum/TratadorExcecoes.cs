using CashFood.Application.Privacidade;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace CashFood.API.Comum;

/// <summary>Última barreira: corridas que só o banco detecta viram 409; o resto é 500 sem detalhe interno.</summary>
public sealed class TratadorExcecoes(ILogger<TratadorExcecoes> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception excecao, CancellationToken ct)
    {
        if (excecao is OperationCanceledException && http.RequestAborted.IsCancellationRequested) return true;

        var (status, codigo, titulo) = excecao switch
        {
            BadHttpRequestException b => (b.StatusCode, "requisicao_invalida", "A requisição é inválida ou grande demais."),
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } => (409, "registro_duplicado", "Este registro já existe ou acabou de ser criado por outra pessoa."),
            PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } => (422, "referencia_invalida", "A operação faz referência a um registro que não existe ou está em uso."),
            PostgresException { SqlState: PostgresErrorCodes.CheckViolation or PostgresErrorCodes.NumericValueOutOfRange } => (422, "valor_invalido", "Um dos valores está fora do limite permitido."),
            PostgresException { SqlState: PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure } => (409, "tente_novamente", "Outra operação alterou os mesmos dados. Tente de novo."),
            _ => (500, "erro_interno", "Ocorreu um erro inesperado.")
        };
        if (status >= 500) log.LogError(excecao, "Erro não tratado em {Metodo} {Caminho}", http.Request.Method, CaminhoSeguro.Mascarar(http.Request.Path));
        else log.LogWarning("{Codigo} em {Metodo} {Caminho}: {Erro}", codigo, http.Request.Method, CaminhoSeguro.Mascarar(http.Request.Path), excecao.Message);

        http.Response.StatusCode = status;
        await http.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = titulo, Type = $"urn:cashfood:{codigo}" }, ct);
        return true;
    }
}
