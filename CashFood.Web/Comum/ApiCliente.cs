using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using CashFood.Application.Comum;
using CashFood.Application.Produtos;
using CashFood.Domain.Comum;

namespace CashFood.Web.Comum;

public sealed class SessaoExpiradaException : Exception;

/// <summary>Falha ao carregar os dados de uma página (não de um formulário).</summary>
public sealed class ApiException(Erro erro) : Exception(erro.Mensagem)
{
    public Erro Erro { get; } = erro;
}

/// <summary>Acesso à API. Falha de negócio volta como Resultado; sessão expirada e indisponibilidade são exceções tratadas no pipeline.</summary>
public sealed class ApiCliente(HttpClient http)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public async Task<T> ObterAsync<T>(string caminho, CancellationToken ct = default)
    {
        var resultado = await EnviarAsync<T>(HttpMethod.Get, caminho, null, ct);
        return resultado.Sucesso ? resultado.Valor : throw new ApiException(resultado.Erro!);
    }

    /// <summary>Nulo quando o registro não existe; outras falhas interrompem a página.</summary>
    public async Task<T?> TentarObterAsync<T>(string caminho, CancellationToken ct = default) where T : class
    {
        var resultado = await EnviarAsync<T>(HttpMethod.Get, caminho, null, ct);
        return resultado.Sucesso ? resultado.Valor : resultado.Erro!.Tipo == TipoErro.NaoEncontrado ? null : throw new ApiException(resultado.Erro);
    }

    public Task<Resultado<T>> CriarAsync<T>(string caminho, object? corpo, CancellationToken ct = default) => EnviarAsync<T>(HttpMethod.Post, caminho, corpo, ct);
    public Task<Resultado<T>> AlterarAsync<T>(string caminho, object? corpo, CancellationToken ct = default) => EnviarAsync<T>(HttpMethod.Put, caminho, corpo, ct);
    public Task<Resultado<Nada>> ExcluirAsync(string caminho, CancellationToken ct = default) => EnviarAsync<Nada>(HttpMethod.Delete, caminho, null, ct);

    /// <summary>Cadastro com id opcional: POST quando novo, PUT quando existente.</summary>
    public Task<Resultado<long>> SalvarAsync(string recurso, long? id, object corpo, CancellationToken ct = default) =>
        id is null ? CriarAsync<long>(recurso, corpo, ct) : AlterarAsync<long>($"{recurso}/{id}", corpo, ct);

    public async Task<IReadOnlyList<ProdutoResumo>> TodosProdutosAsync(IEnumerable<TipoProduto> tipos, CancellationToken ct = default)
    {
        var filtro = string.Concat(tipos.Select(t => $"&tipos={t}"));
        var todos = new List<ProdutoResumo>();
        for (var pagina = 1; ; pagina++)
        {
            var parte = await ObterAsync<Pagina<ProdutoResumo>>($"produtos?tamanho=200&pagina={pagina}{filtro}", ct);
            todos.AddRange(parte.Itens);
            if (pagina >= parte.TotalPaginas) return todos;
        }
    }

    public async Task<Resultado<T>> EnviarArquivoAsync<T>(HttpMethod metodo, string caminho, IFormFile arquivo, (string Nome, string Valor)? campo, CancellationToken ct)
    {
        using var conteudo = new MultipartFormDataContent();
        using var parte = new StreamContent(arquivo.OpenReadStream());
        parte.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        conteudo.Add(parte, "arquivo", arquivo.FileName is { Length: > 0 } nome ? nome : "arquivo");
        if (campo is { } c) conteudo.Add(new StringContent(c.Valor), c.Nome);
        using var requisicao = new HttpRequestMessage(metodo, $"api/v1/{caminho}") { Content = conteudo };
        using var resposta = await http.SendAsync(requisicao, ct);
        return await LerAsync<T>(resposta, ct);
    }

    private async Task<Resultado<T>> EnviarAsync<T>(HttpMethod metodo, string caminho, object? corpo, CancellationToken ct)
    {
        using var requisicao = new HttpRequestMessage(metodo, $"api/v1/{caminho}");
        if (corpo is not null) requisicao.Content = JsonContent.Create(corpo, corpo.GetType(), options: Json);
        using var resposta = await http.SendAsync(requisicao, ct);
        return await LerAsync<T>(resposta, ct);
    }

    private static async Task<Resultado<T>> LerAsync<T>(HttpResponseMessage resposta, CancellationToken ct)
    {
        if (resposta.StatusCode == HttpStatusCode.NoContent) return Resultado.De<T>(default!);
        if (resposta.IsSuccessStatusCode) return Resultado.De((await resposta.Content.ReadFromJsonAsync<T>(Json, ct))!);

        Problema? problema = null;
        if (resposta.Content.Headers.ContentType?.MediaType?.Contains("json") == true)
            problema = await resposta.Content.ReadFromJsonAsync<Problema>(Json, ct);
        // Login inválido também é 401, mas traz o motivo.
        if (resposta.StatusCode == HttpStatusCode.Unauthorized && problema?.Type?.StartsWith("urn:cashfood:", StringComparison.Ordinal) != true) throw new SessaoExpiradaException();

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
        return new Erro(problema?.Type ?? resposta.StatusCode.ToString(), mensagem, tipo, problema?.Campos);
    }

    private sealed record Problema(string? Type, string? Title, Dictionary<string, string[]>? Campos, Dictionary<string, string[]>? Errors);
}

/// <summary>Repassa o token guardado no cookie de sessão (cifrado e HttpOnly).</summary>
public sealed class TokenHandler(IHttpContextAccessor contexto) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage requisicao, CancellationToken ct)
    {
        if (contexto.HttpContext?.User.FindFirst("token")?.Value is { } token) requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return base.SendAsync(requisicao, ct);
    }
}
