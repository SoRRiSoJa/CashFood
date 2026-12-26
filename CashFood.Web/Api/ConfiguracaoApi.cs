using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CashFood.Domain.Comum;
using Microsoft.Extensions.Http.Resilience;
using Refit;

namespace CashFood.Web.Api;

public sealed class SessaoExpiradaException : Exception;

/// <summary>A API recusou a chamada. Em páginas, vira a tela de erro; em comandos, volta como Resultado.</summary>
public sealed class ApiException(Erro erro) : Exception(erro.Mensagem)
{
    public Erro Erro { get; } = erro;
}

public static class ConfiguracaoApi
{
    // O Refit só usa reflexão para ler JSON quando o resolvedor é declarado.
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() }, TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    public static RefitSettings Ajustes() => new(new SystemTextJsonContentSerializer(Json))
    {
        ExceptionFactory = async resposta => resposta.IsSuccessStatusCode ? null : await FalhaAsync(resposta),
        // Rede fora do ar segue como HttpRequestException, que a página de erro reconhece.
        TransportExceptionFactory = (_, e, _) => e
    };

    public static IServiceCollection AddCashFoodApi(this IServiceCollection services, string url)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<TokenHandler>();
        services.AddRefitGeneratedClient<ICashFoodApi>(Ajustes())
            .ConfigureHttpClient(c => c.BaseAddress = new Uri(new Uri(url), "/api/v1"))
            .AddHttpMessageHandler<TokenHandler>()
            // Repete só leitura: gravação repetida poderia lançar o consumo duas vezes.
            .AddStandardResilienceHandler().Configure(o =>
            {
                o.Retry.DisableForUnsafeHttpMethods();
                // A busca de notas espera a SEFAZ, que pode levar dezenas de segundos.
                o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(80);
                o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(90);
                o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(160);
            });
        return services;
    }

    private static async Task<Exception> FalhaAsync(HttpResponseMessage resposta)
    {
        Problema? problema = null;
        if (resposta.Content.Headers.ContentType?.MediaType?.Contains("json") == true) problema = await resposta.Content.ReadFromJsonAsync<Problema>(Json);
        // Login inválido também é 401, mas traz o motivo.
        if (resposta.StatusCode == HttpStatusCode.Unauthorized && problema?.Type?.StartsWith("urn:cashfood:", StringComparison.Ordinal) != true) return new SessaoExpiradaException();

        var tipo = resposta.StatusCode switch
        {
            HttpStatusCode.NotFound => TipoErro.NaoEncontrado,
            HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized => TipoErro.NaoAutorizado,
            HttpStatusCode.Conflict => TipoErro.Conflito,
            HttpStatusCode.BadRequest => TipoErro.Validacao,
            _ => TipoErro.Regra
        };
        var mensagem = resposta.StatusCode switch
        {
            HttpStatusCode.TooManyRequests => "Muitas tentativas. Aguarde um minuto.",
            HttpStatusCode.Forbidden when problema is null => "Seu nível de acesso não permite esta operação.",
            _ => problema?.Errors is { Count: > 0 } e ? string.Join(" ", e.Values.SelectMany(x => x)) : problema?.Title ?? "Não foi possível concluir a operação."
        };
        return new ApiException(new Erro(problema?.Type ?? resposta.StatusCode.ToString(), mensagem, tipo, problema?.Campos));
    }

    private sealed record Problema(string? Type, string? Title, Dictionary<string, string[]>? Campos, Dictionary<string, string[]>? Errors);
}

/// <summary>Repassa o token guardado no cookie de sessão (cifrado e HttpOnly).</summary>
public sealed class TokenHandler(IHttpContextAccessor contexto) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage requisicao, CancellationToken ct)
    {
        if (requisicao.Headers.Authorization is null && contexto.HttpContext?.User.FindFirst("token")?.Value is { } token) requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return base.SendAsync(requisicao, ct);
    }
}
