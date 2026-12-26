using CashFood.Application.Cadastros;
using CashFood.Application.Entregas;
using CashFood.Application.Produtos;
using CashFood.Application.Seguranca;
using CashFood.Domain.Comum;
using Refit;

namespace CashFood.Web.Api;

public static class Chamadas
{
    /// <summary>Recusa da API vira Resultado. Sessão expirada e indisponibilidade continuam como exceção.</summary>
    public static async Task<Resultado<T>> Tentar<T>(Task<T> chamada)
    {
        try { return Resultado.De(await chamada); }
        catch (ApiException e) { return e.Erro; }
    }

    public static async Task<Resultado<Nada>> Tentar(Task chamada)
    {
        try { await chamada; return Nada.Valor; }
        catch (ApiException e) { return e.Erro; }
    }

    /// <summary>Nulo quando o registro não existe; outras falhas interrompem a página.</summary>
    public static async Task<T?> OuNulo<T>(Task<T> chamada) where T : class
    {
        try { return await chamada; }
        catch (ApiException e) when (e.Erro.Tipo == TipoErro.NaoEncontrado) { return null; }
    }

    public static StreamPart Arquivo(IFormFile arquivo) => new(arquivo.OpenReadStream(), arquivo.FileName is { Length: > 0 } nome ? nome : "arquivo", "application/octet-stream");

    public static async Task<IReadOnlyList<ProdutoResumo>> TodosProdutosAsync(this ICashFoodApi api, TipoProduto[] tipos, CancellationToken ct)
    {
        var todos = new List<ProdutoResumo>();
        for (var pagina = 1; ; pagina++)
        {
            var parte = await api.ProdutosAsync(null, tipos, null, false, false, pagina, 200, ct);
            todos.AddRange(parte.Itens);
            if (pagina >= parte.TotalPaginas) return todos;
        }
    }

    // Cadastro com id opcional: POST quando novo, PUT quando existente.
    public static Task<long> SalvarAsync(this ICashFoodApi api, SalvarEntregador c, CancellationToken ct) => c.Id is { } id ? api.AlterarEntregadorAsync(id, c, ct) : api.CriarEntregadorAsync(c, ct);
    public static Task<long> SalvarAsync(this ICashFoodApi api, SalvarCategoria c, CancellationToken ct) => c.Id is { } id ? api.AlterarCategoriaAsync(id, c, ct) : api.CriarCategoriaAsync(c, ct);
    public static Task<long> SalvarAsync(this ICashFoodApi api, SalvarGrupo c, CancellationToken ct) => c.Id is { } id ? api.AlterarGrupoAsync(id, c, ct) : api.CriarGrupoAsync(c, ct);
    public static Task<long> SalvarAsync(this ICashFoodApi api, SalvarMesa c, CancellationToken ct) => c.Id is { } id ? api.AlterarMesaAsync(id, c, ct) : api.CriarMesaAsync(c, ct);
    public static Task<long> SalvarAsync(this ICashFoodApi api, SalvarContaCorrente c, CancellationToken ct) => c.Id is { } id ? api.AlterarContaAsync(id, c, ct) : api.CriarContaAsync(c, ct);
    public static Task<long> SalvarAsync(this ICashFoodApi api, SalvarMeioPagamento c, CancellationToken ct) => c.Id is { } id ? api.AlterarMeioAsync(id, c, ct) : api.CriarMeioAsync(c, ct);
    public static Task<long> SalvarAsync(this ICashFoodApi api, SalvarUsuario c, CancellationToken ct) => c.Id is { } id ? api.AlterarUsuarioAsync(id, c, ct) : api.CriarUsuarioAsync(c, ct);
    public static Task<long> SalvarAsync(this ICashFoodApi api, SalvarFuncionario c, CancellationToken ct) => c.Id is { } id ? api.AlterarFuncionarioAsync(id, c, ct) : api.CriarFuncionarioAsync(c, ct);
    public static Task<long> SalvarAsync(this ICashFoodApi api, string papel, SalvarParceiro c, CancellationToken ct) => c.Id is { } id ? api.AlterarParceiroAsync(papel, id, c, ct) : api.CriarParceiroAsync(papel, c, ct);
}
