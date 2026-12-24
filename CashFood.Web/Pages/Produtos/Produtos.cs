using CashFood.Application.Cadastros;
using CashFood.Application.Comum;
using CashFood.Application.Cozinha;
using CashFood.Application.Estoque;
using CashFood.Application.Produtos;
using CashFood.Domain.Comum;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CashFood.Web.Pages;

public sealed class ProdutosModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public TipoProduto? Tipo { get; set; }
    [BindProperty(SupportsGet = true)] public long? Grupo { get; set; }
    [BindProperty(SupportsGet = true)] public bool Inativos { get; set; }
    public Pagina<ProdutoResumo> Lista { get; private set; } = null!;
    public List<SelectListItem> Grupos { get; private set; } = [];

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Lista = await Api.ObterAsync<Pagina<ProdutoResumo>>(Consulta.Montar("produtos", ("busca", Busca), ("tipos", Tipo), ("grupoId", Grupo), ("inativos", Inativos), ("pagina", Math.Max(pagina, 1))), ct);
        Grupos = Opcoes(await Api.ObterAsync<IReadOnlyList<GrupoDto>>("grupos", ct), g => g.Id, g => g.Descricao);
    }
}

public sealed class ProdutoEditarModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    [BindProperty] public ProdutoDados Dados { get; set; } = new();
    public List<SelectListItem> Grupos { get; private set; } = [];

    public async Task OnGetAsync(TipoProduto? tipo, CancellationToken ct)
    {
        Dados = Id is null ? new ProdutoDados { Tipo = tipo ?? TipoProduto.INSUMO, UnidadeMedida = UnidadeMedida.UN } : await Api.ObterAsync<ProdutoDados>($"produtos/{Id}", ct);
        await CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var salvo = await Api.SalvarAsync("produtos", Id, Dados, ct);
            if (Aceitar(salvo))
            {
                Avisar($"{Dados.Descricao} salvo.");
                // Produto novo que precisa de composição segue direto para ela.
                return Redirect(Id is not null ? "/Produtos" : Dados.Tipo switch
                {
                    TipoProduto.PRE_PREPARO or TipoProduto.FICHA_TECNICA => $"/Cozinha/Ficha/{salvo.Valor}",
                    TipoProduto.COMBO => $"/Cozinha/Combo/{salvo.Valor}",
                    _ => "/Produtos"
                });
            }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct) => Grupos = Opcoes(await Api.ObterAsync<IReadOnlyList<GrupoDto>>("grupos", ct), g => g.Id, g => $"{g.Categoria}: {g.Descricao}");
}

public sealed class FichasModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public TipoProduto? Tipo { get; set; }
    public IReadOnlyList<FichaResumo> Lista { get; private set; } = [];
    public decimal CmvAlvo { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Lista = await Api.ObterAsync<IReadOnlyList<FichaResumo>>(Consulta.Montar("fichas-tecnicas", ("busca", Busca), ("tipo", Tipo)), ct);
        CmvAlvo = (await Api.ObterAsync<ParametrosDto>("parametros", ct)).CmvAlvo;
    }
}

public sealed class FichaModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    [BindProperty] public decimal Rendimento { get; set; }
    [BindProperty] public int? Porcoes { get; set; }
    [BindProperty] public int? TempoPreparo { get; set; }
    [BindProperty] public string? ModoPreparo { get; set; }
    [BindProperty] public List<FichaItemEntrada> Itens { get; set; } = [];
    public ProdutoDados Produto { get; private set; } = null!;
    public FichaDto? Vigente { get; private set; }
    public IReadOnlyList<ProdutoResumo> Componentes { get; private set; } = [];
    public decimal CmvAlvo { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        await CarregarAsync(ct);
        Rendimento = Vigente?.Rendimento ?? 1;
        (Porcoes, TempoPreparo, ModoPreparo) = (Vigente?.Porcoes, Vigente?.TempoPreparo, Vigente?.ModoPreparo);
        Itens = Vigente?.Itens.Select(i => new FichaItemEntrada(i.ProdutoId, i.Quantidade, i.UnidadeMedida, i.FatorCorrecao)).ToList() ?? [];
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Api.AlterarAsync<long>($"fichas-tecnicas/{Id}", new SalvarFicha(Id, Rendimento, Porcoes, TempoPreparo, ModoPreparo, Itens), ct)))
        {
            Avisar("Nova versão da ficha salva.");
            return Redirect($"/Cozinha/Ficha/{Id}");
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Produto = await Api.ObterAsync<ProdutoDados>($"produtos/{Id}", ct);
        Vigente = await Api.TentarObterAsync<FichaDto>($"fichas-tecnicas/{Id}", ct);
        Componentes = [.. (await Api.TodosProdutosAsync([TipoProduto.INSUMO, TipoProduto.MERCADORIA, TipoProduto.PRE_PREPARO, TipoProduto.FICHA_TECNICA], ct)).Where(p => p.Id != Id)];
        CmvAlvo = (await Api.ObterAsync<ParametrosDto>("parametros", ct)).CmvAlvo;
    }
}

public sealed class ProducaoModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty] public RegistrarProducao Dados { get; set; } = null!;
    public IReadOnlyList<FichaResumo> Preparos { get; private set; } = [];
    public Pagina<ProducaoDto> Lista { get; private set; } = null!;

    public Task OnGetAsync(int pagina, long? produto, CancellationToken ct)
    {
        Dados = new RegistrarProducao(produto ?? 0, 0, 0, Formatos.Hoje, null, null, Guid.NewGuid());
        return CarregarAsync(pagina, ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Api.CriarAsync<long>("producoes", Dados, ct)))
        {
            Avisar("Produção registrada. Os ingredientes saíram do estoque e o pré-preparo entrou.");
            return Redirect("/Cozinha/Producao");
        }
        await CarregarAsync(1, ct);
        return Page();
    }

    private async Task CarregarAsync(int pagina, CancellationToken ct)
    {
        Preparos = [.. (await Api.ObterAsync<IReadOnlyList<FichaResumo>>("fichas-tecnicas?tipo=PRE_PREPARO", ct)).Where(f => f.Versao is not null)];
        Lista = await Api.ObterAsync<Pagina<ProducaoDto>>($"producoes?pagina={Math.Max(pagina, 1)}", ct);
    }
}

public sealed class CombosModel(ApiCliente api) : PaginaBase(api)
{
    public IReadOnlyList<ProdutoResumo> Lista { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) => Lista = await Api.TodosProdutosAsync([TipoProduto.COMBO], ct);
}

public sealed class ComboModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    [BindProperty] public List<ComboItemEntrada> Itens { get; set; } = [];
    public ProdutoDados Produto { get; private set; } = null!;
    public IReadOnlyList<ProdutoResumo> Opcoes_ { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        await CarregarAsync(ct);
        var combo = await Api.TentarObterAsync<ComboDto>($"combos/{Id}", ct);
        Itens = combo?.Itens.Select(i => new ComboItemEntrada(i.Etapa, i.EtapaDescricao, i.ProdutoId, i.Quantidade, i.ValorAdicional)).ToList() ?? [];
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Api.AlterarAsync<Nada>($"combos/{Id}", new SalvarCombo(Id, Itens), ct)))
        {
            Avisar("Combo salvo.");
            return Redirect("/Cozinha/Combos");
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Produto = await Api.ObterAsync<ProdutoDados>($"produtos/{Id}", ct);
        Opcoes_ = await Api.TodosProdutosAsync([TipoProduto.MERCADORIA, TipoProduto.FICHA_TECNICA, TipoProduto.PRE_PREPARO, TipoProduto.INSUMO], ct);
    }
}

public sealed class EstoqueModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public bool Baixo { get; set; }
    public Pagina<ProdutoResumo> Lista { get; private set; } = null!;

    public async Task OnGetAsync(int pagina, CancellationToken ct) =>
        Lista = await Api.ObterAsync<Pagina<ProdutoResumo>>(Consulta.Montar("produtos", ("busca", Busca), ("tipos", TipoProduto.INSUMO), ("tipos", TipoProduto.MERCADORIA), ("tipos", TipoProduto.PRE_PREPARO),
            ("estoqueBaixo", Baixo), ("pagina", Math.Max(pagina, 1))), ct);

    public async Task<IActionResult> OnPostAjustarAsync(long produtoId, decimal? novoSaldo, string? motivo, string? volta, CancellationToken ct)
    {
        var destino = Url.IsLocalUrl(volta) ? volta : "/Estoque";
        if (novoSaldo is null) { TempData["Erro"] = "Informe a quantidade contada."; return LocalRedirect(destino); }
        return Concluir(await Api.CriarAsync<Nada>("estoque/ajustes", new AjustarEstoque(produtoId, novoSaldo.Value, motivo ?? ""), ct), "Saldo ajustado.", destino);
    }
}

public sealed class MovimentosModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Produto { get; set; }
    [BindProperty(SupportsGet = true)] public OrigemMovimento? Origem { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    public Pagina<MovimentoDto> Lista { get; private set; } = null!;
    public List<SelectListItem> Produtos { get; private set; } = [];

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Lista = await Api.ObterAsync<Pagina<MovimentoDto>>(Consulta.Montar("estoque/movimentos", ("produtoId", Produto), ("origem", Origem), ("de", De), ("ate", Ate), ("pagina", Math.Max(pagina, 1))), ct);
        Produtos = Opcoes(await Api.TodosProdutosAsync([TipoProduto.INSUMO, TipoProduto.MERCADORIA, TipoProduto.PRE_PREPARO], ct), p => p.Id, p => p.Descricao);
    }
}
