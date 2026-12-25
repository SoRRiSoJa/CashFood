using CashFood.Application.Cadastros;
using CashFood.Application.Comum;
using CashFood.Application.Notas;
using CashFood.Application.Produtos;
using CashFood.Domain.Comum;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CashFood.Web.Pages;

public sealed class NotasModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    public Pagina<NotaResumo> Lista { get; private set; } = null!;
    public IReadOnlyList<ImportacaoResumo> Pendentes { get; private set; } = [];

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Lista = await Api.ObterAsync<Pagina<NotaResumo>>(Consulta.Montar("notas", ("busca", Busca), ("de", De), ("ate", Ate), ("pagina", Math.Max(pagina, 1))), ct);
        Pendentes = await Api.ObterAsync<IReadOnlyList<ImportacaoResumo>>("notas/importacoes", ct);
    }

    public async Task<IActionResult> OnPostEnviarAsync(IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) { TempData["Erro"] = "Escolha o arquivo XML da NF-e."; return Redirect("/Notas"); }
        var id = await Api.EnviarArquivoAsync<Guid>(HttpMethod.Post, "notas/importacoes", arquivo, null, ct);
        return id.Sucesso ? Redirect($"/Notas/Importar/{id.Valor}") : Concluir(id, "", "/Notas");
    }

    public async Task<IActionResult> OnPostDescartarAsync(Guid id, CancellationToken ct) =>
        Concluir(await Api.ExcluirAsync($"notas/importacoes/{id}", ct), "Importação descartada. O XML pode ser enviado de novo.", "/Notas");
}

/// <summary>Notas emitidas contra o CNPJ, recebidas da fila da SEFAZ.</summary>
public sealed class SefazModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public bool Todas { get; set; }
    public SituacaoSefaz Situacao { get; private set; } = null!;
    public Pagina<NotaDestinada> Lista { get; private set; } = null!;
    /// <summary>A busca é uma chave de acesso que ainda não está na lista: dá para consultar na SEFAZ.</summary>
    public string? ChaveNova { get; private set; }

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Situacao = await Api.ObterAsync<SituacaoSefaz>("sefaz", ct);
        var chave = Documento.Normalizar(Busca) is { Length: 44 } c ? c : null;
        // Quem cola a chave quer aquela nota, mesmo que já tenha sido lançada ou cancelada.
        Lista = await Api.ObterAsync<Pagina<NotaDestinada>>(Consulta.Montar("sefaz/notas", ("busca", chave ?? Busca), ("todas", Todas || chave is not null), ("pagina", Math.Max(pagina, 1))), ct);
        if (Lista.Itens.Count == 0) ChaveNova = chave;
    }

    public async Task<IActionResult> OnPostSincronizarAsync(CancellationToken ct)
    {
        var r = await Api.CriarAsync<int>("sefaz/sincronizar", null, ct);
        return Concluir(r, r.Sucesso && r.Valor > 0 ? "Consulta feita. A lista foi atualizada." : "Consulta feita. Não há notas novas.", "/Notas/Sefaz");
    }

    public async Task<IActionResult> OnPostBaixarAsync(string? chave, bool ciencia, CancellationToken ct)
    {
        var volta = $"/Notas/Sefaz?busca={Uri.EscapeDataString(chave ?? "")}";
        var r = await Api.CriarAsync<NotaBaixada>($"sefaz/notas/{Uri.EscapeDataString(chave ?? "")}/baixar{(ciencia ? "?ciencia=true" : "")}", null, ct);
        if (r.Sucesso && r.Valor.ImportacaoId is { } id) return Redirect($"/Notas/Importar/{id}");
        return Concluir(r, ciencia ? "Ciência registrada. A SEFAZ ainda está liberando o XML: tente baixar de novo em alguns minutos." : "Nota localizada. Para receber o XML, registre a ciência da operação.", volta);
    }
}

public sealed class NotaModel(ApiCliente api) : PaginaBase(api)
{
    public NotaDto Dados { get; private set; } = null!;
    public async Task OnGetAsync(long id, CancellationToken ct) => Dados = await Api.ObterAsync<NotaDto>($"notas/{id}", ct);
}

/// <summary>Item da NF-e na conferência: ligado a um produto existente ou a um novo.</summary>
public sealed class LinhaImportacao
{
    public int NumeroItem { get; set; }
    public long? ProdutoId { get; set; }
    public decimal QtdeEmbalagem { get; set; }
    public decimal QuantidadeRecebida { get; set; }
    public string? NovaDescricao { get; set; }
    public TipoProduto NovoTipo { get; set; }
    public UnidadeMedida NovaUnidade { get; set; }
    public long NovoGrupo { get; set; }
}

public sealed class LinhaParcela
{
    public DateOnly Vencimento { get; set; }
    public decimal Valor { get; set; }
}

public sealed class ImportarModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public DateOnly DataRecebimento { get; set; }
    [BindProperty] public long? MeioPagamentoId { get; set; }
    [BindProperty] public string? Observacao { get; set; }
    [BindProperty] public List<LinhaImportacao> Itens { get; set; } = [];
    [BindProperty] public List<LinhaParcela> Parcelas { get; set; } = [];
    public PreviaImportacao Previa { get; private set; } = null!;
    public IReadOnlyList<ProdutoResumo> Produtos { get; private set; } = [];
    public List<SelectListItem> Grupos { get; private set; } = [];
    public List<SelectListItem> Meios { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        await CarregarAsync(ct);
        DataRecebimento = Formatos.Hoje;
        Itens = [.. Previa.Itens.Select(i => new LinhaImportacao
        {
            NumeroItem = i.Item.Numero, ProdutoId = i.ProdutoId, QtdeEmbalagem = i.QtdeEmbalagem, QuantidadeRecebida = i.Item.Quantidade, NovaDescricao = i.Item.Descricao,
            NovoTipo = TipoProduto.INSUMO, NovaUnidade = Unidades.DaNfe(i.Item.UnidadeCompra) ?? Unidades.DaNfe(i.Item.UnidadeTributavel) ?? UnidadeMedida.UN
        })];
        var nota = Previa.Nota;
        Parcelas = nota.SemPagamento ? [] : nota.Duplicatas.Count > 0
            ? [.. nota.Duplicatas.Select(d => new LinhaParcela { Vencimento = d.Vencimento, Valor = d.Valor })]
            : [new LinhaParcela { Vencimento = Formatos.Hoje, Valor = nota.ValorNota }];
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var comando = new ConfirmarImportacao(Id, DataRecebimento, MeioPagamentoId, [.. Parcelas.Select(p => new ParcelaNota(p.Vencimento, p.Valor))], Observacao,
                [.. Itens.Select(i => new VinculoItem(i.NumeroItem, i.ProdutoId, i.ProdutoId is null ? new NovoProduto(i.NovaDescricao, i.NovoTipo, i.NovaUnidade, i.NovoGrupo) : null, i.QtdeEmbalagem, i.QuantidadeRecebida))]);
            var nota = await Api.CriarAsync<long>($"notas/importacoes/{Id}/confirmar", comando, ct);
            if (Aceitar(nota))
            {
                Avisar("Nota lançada. Estoque, custo médio e contas a pagar foram atualizados.");
                return Redirect($"/Notas/Ver/{nota.Valor}");
            }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Previa = await Api.ObterAsync<PreviaImportacao>($"notas/importacoes/{Id}", ct);
        Produtos = await Api.TodosProdutosAsync([TipoProduto.INSUMO, TipoProduto.MERCADORIA], ct);
        Grupos = Opcoes(await Api.ObterAsync<IReadOnlyList<GrupoDto>>("grupos", ct), g => g.Id, g => g.Descricao);
        Meios = Opcoes((await Api.ObterAsync<IReadOnlyList<MeioPagamentoDto>>("meios-pagamento", ct)).Where(m => m.Ativo), m => m.Id, m => m.Descricao);
    }
}

public sealed class NovaNotaModel(ApiCliente api) : PaginaBase(api)
{
    public sealed class Formulario
    {
        public Guid Chave { get; set; } = Guid.NewGuid();
        public long FornecedorId { get; set; }
        public string NumeroNota { get; set; } = "";
        public string Serie { get; set; } = "1";
        public DateOnly? DataPedido { get; set; }
        public DateOnly DataNota { get; set; }
        public DateOnly DataRecebimento { get; set; }
        public decimal BaseCalculoIcms { get; set; }
        public decimal ValorIcms { get; set; }
        public decimal BaseIcmsSubst { get; set; }
        public string? Observacao { get; set; }
        public long MeioPagamentoId { get; set; }
        public List<DateOnly> Vencimentos { get; set; } = [];
        public List<ItemNotaEntrada> Itens { get; set; } = [];
    }

    [BindProperty] public Formulario Dados { get; set; } = new();
    public List<SelectListItem> Fornecedores { get; private set; } = [];
    public List<SelectListItem> Meios { get; private set; } = [];
    public IReadOnlyList<ProdutoResumo> Produtos { get; private set; } = [];

    public static ItemNotaEntrada ItemVazio { get; } = new(0, "UN", 0, 0, 1, 0, 0, 0, 0, 0);

    public Task OnGetAsync(CancellationToken ct)
    {
        Dados = new Formulario { DataNota = Formatos.Hoje, DataRecebimento = Formatos.Hoje, Vencimentos = [Formatos.Hoje], Itens = [ItemVazio] };
        return CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var d = Dados;
            // Sem quantidade recebida informada, vale a quantidade da nota.
            var itens = d.Itens.Select(i => i.QuantidadeRecebida == 0 ? i with { QuantidadeRecebida = i.QuantidadeCompra } : i).ToList();
            var nota = await Api.CriarAsync<long>("notas", new ReceberNota(d.FornecedorId, d.NumeroNota ?? "", d.Serie ?? "", d.DataPedido, d.DataNota, d.DataRecebimento, d.BaseCalculoIcms, d.ValorIcms,
                d.BaseIcmsSubst, d.Observacao, d.MeioPagamentoId, d.Vencimentos, itens, d.Chave), ct);
            if (Aceitar(nota)) { Avisar("Nota lançada."); return Redirect($"/Notas/Ver/{nota.Valor}"); }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Fornecedores = Opcoes((await Api.ObterAsync<Pagina<PessoaResumo>>("fornecedores?tamanho=200", ct)).Itens, f => f.Id, f => f.NomeFantasia ?? f.Nome);
        Produtos = await Api.TodosProdutosAsync([TipoProduto.INSUMO, TipoProduto.MERCADORIA], ct);
        Meios = Opcoes((await Api.ObterAsync<IReadOnlyList<MeioPagamentoDto>>("meios-pagamento", ct)).Where(m => m.Ativo), m => m.Id, m => m.Descricao);
    }
}
