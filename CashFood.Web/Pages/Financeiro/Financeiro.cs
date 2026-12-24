using CashFood.Application.Cadastros;
using CashFood.Application.Comum;
using CashFood.Application.Financeiro;
using CashFood.Domain.Comum;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CashFood.Web.Pages;

public sealed class TitulosModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string Lado { get; set; } = "Pagar";
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public StatusTitulo? Status { get; set; }
    [BindProperty(SupportsGet = true)] public long? Conta { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    public TipoTitulo Tipo => Lado.Equals("Receber", StringComparison.OrdinalIgnoreCase) ? TipoTitulo.RECEBER : TipoTitulo.PAGAR;
    public ListaTitulos Lista { get; private set; } = null!;
    public List<SelectListItem> Meios { get; private set; } = [];
    public List<SelectListItem> Contas { get; private set; } = [];

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Lista = await Api.ObterAsync<ListaTitulos>(Consulta.Montar("titulos", ("tipo", Tipo), ("status", Status), ("contaCorrenteId", Conta), ("busca", Busca), ("de", De), ("ate", Ate), ("pagina", Math.Max(pagina, 1))), ct);
        Meios = Opcoes((await Api.ObterAsync<IReadOnlyList<MeioPagamentoDto>>("meios-pagamento", ct)).Where(m => m.Ativo), m => m.Id, m => m.Descricao);
        Contas = Opcoes(await Api.ObterAsync<IReadOnlyList<ContaCorrenteDto>>("contas-correntes", ct), c => c.Id, c => c.Descricao);
    }

    private string Volta(string? volta) => Url.IsLocalUrl(volta) ? volta : $"/Financeiro/{Lado}";

    public async Task<IActionResult> OnPostLancarAsync(LancarTitulo dados, string? volta, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<int>("titulos", dados with { Tipo = Tipo, Parcelas = Math.Max(dados.Parcelas, 1) }, ct), "Lançamento gravado.", Volta(volta));

    public async Task<IActionResult> OnPostQuitarAsync(QuitarTitulo dados, string? volta, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<Nada>($"titulos/{dados.Id}/quitar", dados, ct), Tipo == TipoTitulo.PAGAR ? "Pagamento registrado." : "Recebimento registrado.", Volta(volta));

    public async Task<IActionResult> OnPostCancelarAsync(long id, string? volta, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<Nada>($"titulos/{id}/cancelar", null, ct), "Lançamento cancelado.", Volta(volta));
}

public sealed class ContasModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty] public SalvarContaCorrente Dados { get; set; } = null!;
    public IReadOnlyList<ContaCorrenteDto> Lista { get; private set; } = [];
    public List<SelectListItem> Bancos { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        await CarregarAsync(ct);
        Dados = Lista.FirstOrDefault(c => c.Id == id) is { } c ? new(c.Id, c.Descricao, c.Agencia, c.Conta, c.BancoId, c.ContaCaixa, c.SaldoInicial) : new(null, "", null, null, null, false, 0);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Api.SalvarAsync("contas-correntes", Dados.Id, Dados, ct))) { Avisar("Conta salva."); return Redirect("/Financeiro/Contas"); }
        await CarregarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Api.AlterarAsync<Nada>($"cadastros/CONTA_CORRENTE/{id}/ativo", ativo, ct), ativo ? "Conta reativada." : "Conta inativada.", "/Financeiro/Contas");

    private async Task CarregarAsync(CancellationToken ct)
    {
        Lista = await Api.ObterAsync<IReadOnlyList<ContaCorrenteDto>>("contas-correntes", ct);
        Bancos = Opcoes(await Api.ObterAsync<IReadOnlyList<ItemLista>>("bancos", ct), b => b.Id, b => b.Nome);
    }
}

public sealed class MeiosModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty] public SalvarMeioPagamento Dados { get; set; } = null!;
    public IReadOnlyList<MeioPagamentoDto> Lista { get; private set; } = [];
    public List<SelectListItem> Contas { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        await CarregarAsync(ct);
        Dados = Lista.FirstOrDefault(m => m.Id == id) is { } m ? new(m.Id, m.Descricao, m.Tipo, m.PrazoRecebimento, m.MaxParcelas, m.Taxa, m.ContaCorrenteId) : new(null, "", TipoMeioPagamento.CARTAO_CREDITO, 30, 1, 0, 0);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Api.SalvarAsync("meios-pagamento", Dados.Id, Dados, ct))) { Avisar("Forma de pagamento salva."); return Redirect("/Financeiro/Meios"); }
        await CarregarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Api.AlterarAsync<Nada>($"cadastros/MEIO_PAGAMENTO/{id}/ativo", ativo, ct), ativo ? "Forma reativada." : "Forma inativada.", "/Financeiro/Meios");

    private async Task CarregarAsync(CancellationToken ct)
    {
        Lista = await Api.ObterAsync<IReadOnlyList<MeioPagamentoDto>>("meios-pagamento", ct);
        Contas = Opcoes((await Api.ObterAsync<IReadOnlyList<ContaCorrenteDto>>("contas-correntes", ct)).Where(c => c.Ativo), c => c.Id, c => c.Descricao);
    }
}
