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

/// <summary>RF_F27: linhas do extrato de uma conta e os títulos que o sistema sugere para cada uma.</summary>
public sealed class ConciliacaoModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Conta { get; set; }
    [BindProperty(SupportsGet = true)] public StatusExtrato Status { get; set; }
    public List<SelectListItem> Contas { get; private set; } = [];
    public PainelConciliacao? Painel { get; private set; }

    /// <summary>"linha:título,título" separado por ponto e vírgula: um depósito de cartão pode reunir centenas de vendas.</summary>
    public static string Compactar(IEnumerable<LinhaConciliacao> linhas) => string.Join(';', linhas.Select(l => $"{l.Linha.Id}:{string.Join(',', l.Titulos.Select(t => t.TituloId))}"));

    public static List<ItemConciliacao> Ler(string? pares)
    {
        var itens = new List<ItemConciliacao>();
        foreach (var par in (pares ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var titulos = par[(par.IndexOf(':') + 1)..].Split(',').Select(t => long.TryParse(t, out var id) ? id : 0).Where(id => id > 0).ToList();
            if (long.TryParse(par.Split(':')[0], out var linha)) itens.Add(new ItemConciliacao(linha, titulos));
        }
        return itens;
    }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var contas = (await Api.ObterAsync<IReadOnlyList<ContaCorrenteDto>>("contas-correntes", ct)).Where(c => c is { Ativo: true, ContaCaixa: false }).ToList();
        Contas = Opcoes(contas, c => c.Id, c => c.Descricao);
        Conta = contas.Any(c => c.Id == Conta) ? Conta : contas.FirstOrDefault()?.Id;
        if (Conta is { } id) Painel = await Api.ObterAsync<PainelConciliacao>(Consulta.Montar("conciliacao", ("contaId", id), ("status", Status)), ct);
    }

    private string Volta => Consulta.Montar("/Financeiro/Conciliacao", ("conta", Conta), ("status", Status == StatusExtrato.PENDENTE ? null : Status));

    public async Task<IActionResult> OnPostImportarAsync(IFormFile? arquivo, CancellationToken ct)
    {
        Status = StatusExtrato.PENDENTE;
        if (arquivo is not { Length: > 0 }) { TempData["Erro"] = "Escolha o arquivo OFX do banco."; return LocalRedirect(Volta); }
        var r = await Api.EnviarArquivoAsync<ResultadoImportacao>(HttpMethod.Post, "conciliacao/extratos", arquivo, ("contaId", $"{Conta ?? 0}"), ct);
        return Concluir(r, r.Sucesso ? Resumo(r.Valor) : "", Volta);
    }

    private static string Resumo(ResultadoImportacao r) => $"Extrato de {r.De.Dia()} a {r.Ate.Dia()}: "
        + (r.Novos == 0 ? "todos os lançamentos já tinham sido importados." : $"{r.Novos} {(r.Novos == 1 ? "lançamento novo" : "lançamentos novos")}{(r.Repetidos > 0 ? $" e {r.Repetidos} já importados antes" : "")}.");

    public async Task<IActionResult> OnPostConciliarAsync(string? pares, CancellationToken ct)
    {
        var r = await Api.CriarAsync<int>("conciliacao", new Conciliar(Ler(pares)), ct);
        return Concluir(r, r.Sucesso && r.Valor > 1 ? $"{r.Valor} linhas conciliadas." : "Linha conciliada.", Volta);
    }

    public async Task<IActionResult> OnPostIgnorarAsync(long id, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<Nada>($"conciliacao/{id}/ignorar", null, ct), "Linha ignorada. Ela continua em Ignoradas.", Volta);

    public async Task<IActionResult> OnPostDesfazerAsync(long id, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<Nada>($"conciliacao/{id}/desfazer", null, ct), "Linha de volta às pendentes.", Volta);
}

public sealed class LinhaExtratoModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty] public List<long> Titulos { get; set; } = [];
    [BindProperty] public bool AceitarDiferenca { get; set; }
    [BindProperty] public long Conta { get; set; }
    [BindProperty] public LancarDoExtrato Dados { get; set; } = null!;
    public DetalheConciliacao Detalhe { get; private set; } = null!;
    public List<SelectListItem> Meios { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        await CarregarAsync(ct);
        Titulos = [.. Detalhe.Sugeridos];
        var descricao = Detalhe.Linha.Descricao;
        Dados = new LancarDoExtrato(Id, 0, descricao[..Math.Min(descricao.Length, 150)], "");
    }

    public async Task<IActionResult> OnPostConciliarAsync(CancellationToken ct)
    {
        var r = await Api.CriarAsync<int>("conciliacao", new Conciliar([new ItemConciliacao(Id, Titulos)], AceitarDiferenca), ct);
        return await FimAsync(r, "Linha conciliada.", ct);
    }

    public async Task<IActionResult> OnPostLancarAsync(CancellationToken ct) =>
        await FimAsync(await Api.CriarAsync<Nada>($"conciliacao/{Id}/lancar", Dados with { LancamentoId = Id, Favorecido = Dados.Favorecido ?? "", Descricao = Dados.Descricao ?? "" }, ct), "Lançamento criado e conciliado.", ct);

    private async Task<IActionResult> FimAsync<T>(Resultado<T> r, string sucesso, CancellationToken ct)
    {
        ModelState.Clear();
        if (Aceitar(r)) { Avisar(sucesso); return Redirect($"/Financeiro/Conciliacao?conta={Conta}"); }
        await CarregarAsync(ct);
        Dados = Dados is { Favorecido: not null } d ? d : new LancarDoExtrato(Id, 0, Detalhe.Linha.Descricao, "");
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Detalhe = await Api.ObterAsync<DetalheConciliacao>(Consulta.Montar($"conciliacao/{Id}", ("busca", Busca)), ct);
        Conta = Detalhe.Linha.ContaCorrenteId;
        Meios = Opcoes((await Api.ObterAsync<IReadOnlyList<MeioPagamentoDto>>("meios-pagamento", ct)).Where(m => m.Ativo && m.ContaCorrenteId == Conta), m => m.Id, m => m.Descricao);
    }
}
