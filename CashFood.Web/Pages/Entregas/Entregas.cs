using CashFood.Application.Cadastros;
using CashFood.Application.Comum;
using CashFood.Application.Entregas;
using CashFood.Application.Vendas;
using CashFood.Domain.Comum;
using CashFood.Domain.Entregas;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CashFood.Web.Pages;

public sealed class EntregasModel(ICashFoodApi api) : PaginaBase(api)
{
    public MapaEntregas Mapa { get; private set; } = null!;
    public bool CaixaAberto { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Mapa = await Api.MapaEntregasAsync(ct);
        CaixaAberto = await Api.CaixaAtualAsync(ct) is not null;
    }

    public IReadOnlyList<EntregaResumo> Com(StatusEntrega status) => [.. Mapa.Entregas.Where(e => e.Status == status)];

    public async Task<IActionResult> OnPostSairAsync(long entregadorId, List<long> pedidos, CancellationToken ct) =>
        Concluir(await Tentar(Api.DespacharAsync(new DespacharEntregas(entregadorId, pedidos), ct)), pedidos.Count == 1 ? "Pedido em rota." : $"{pedidos.Count} pedidos em rota.", "/Entregas");

    public async Task<IActionResult> OnPostProntaAsync(long id, bool pronta, CancellationToken ct) =>
        Concluir(await Tentar(Api.MarcarProntaAsync(id, pronta, ct)), pronta ? $"Pedido {id} pronto para sair." : $"Pedido {id} voltou para a cozinha.", "/Entregas");
}

/// <summary>Endereço e pagamento de uma entrega nova ou já aberta.</summary>
public sealed class DadosEntregaModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    [BindProperty] public EntregaDados Dados { get; set; } = new();
    [BindProperty] public Guid Chave { get; set; } = Guid.NewGuid();
    public MapaEntregas Mapa { get; private set; } = null!;
    public List<SelectListItem> Meios { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        await CarregarAsync(ct);
        if (Id is not { } id) return Page();
        var e = await Api.EntregaAsync(id, ct);
        if (e.Resumo.Status is not (StatusEntrega.PREPARO or StatusEntrega.PRONTA)) return Redirect($"/Entregas/Pedido/{id}");
        var d = e.Dados;
        // A taxa só vem preenchida quando alguém a mudou: em branco, ela continua acompanhando a distância.
        var calculada = d.Ponto is { } p ? (await Api.CotarEntregaAsync(p.Latitude, p.Longitude, ct)).Taxa : null;
        Dados = new EntregaDados
        {
            Destinatario = d.Destinatario, Telefone = d.Telefone, Cep = d.Cep, Endereco = d.Endereco, Numero = d.Numero, Complemento = d.Complemento, Bairro = d.Bairro, Cidade = d.Cidade, Uf = d.Uf,
            Referencia = d.Referencia, Latitude = d.Latitude, Longitude = d.Longitude, TaxaEntrega = d.TaxaEntrega == calculada ? null : d.TaxaEntrega, MeioPagamentoId = d.MeioPagamentoId, TrocoPara = d.TrocoPara
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            if (Id is { } id)
            {
                if (Aceitar(await Tentar(Api.AlterarEntregaAsync(id, new AlterarEntrega(id, Dados), ct)))) { Avisar("Dados da entrega salvos."); return Redirect($"/Entregas/Pedido/{id}"); }
            }
            else
            {
                var criada = await Tentar(Api.CriarEntregaAsync(new CriarEntrega(Dados, Chave), ct));
                if (Aceitar(criada)) { Avisar("Entrega aberta. Agora lance os itens."); return Redirect($"/Entregas/Pedido/{criada.Valor}"); }
            }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Mapa = await Api.MapaEntregasAsync(ct);
        Meios = Opcoes((await Api.MeiosAsync(ct)).Where(m => m.Ativo), m => m.Id, m => m.Descricao);
    }

    // Consultas do formulário. Falha vira nulo: a pessoa sempre pode digitar.
    public async Task<IActionResult> OnGetDestinatarioAsync(string telefone, CancellationToken ct) => new JsonResult(await BuscarAsync(Api.DestinatarioAsync(telefone, ct)));
    public async Task<IActionResult> OnGetCepAsync(string cep, CancellationToken ct) => new JsonResult(await BuscarAsync(Api.CepAsync(cep, ct)));
    public async Task<IActionResult> OnGetCotacaoAsync(decimal latitude, decimal longitude, CancellationToken ct) => new JsonResult(await BuscarAsync(Api.CotarEntregaAsync(latitude, longitude, ct)));

    private static async Task<T?> BuscarAsync<T>(Task<T> consulta) where T : class?
    {
        var r = await Tentar(consulta);
        return r.Sucesso ? r.Valor : null;
    }
}

public sealed class PedidoEntregaModel(ICashFoodApi api, PublicoOpcoes publico) : ComandaModel(api)
{
    public EntregaDetalhe Entrega { get; private set; } = null!;
    public EntregaResumo E => Entrega.Resumo;
    /// <summary>Endereço que o cliente abre para acompanhar o pedido.</summary>
    public string Link { get; private set; } = "";
    public string WhatsApp { get; private set; } = "";
    public bool Alteravel => E.Status is StatusEntrega.PREPARO or StatusEntrega.PRONTA;

    protected override string Aqui => $"/Entregas/Pedido/{Id}";
    protected override string Depois => Aqui;
    public override string De => $"do pedido {Id}";

    public async Task OnGetAsync(CancellationToken ct)
    {
        Entrega = await Api.EntregaAsync(Id, ct);
        Venda = await Api.VendaAsync(Id, ct);
        await CarregarComandaAsync(ct);
        Link = $"{publico.Base(Request)}/Rastreio/{Entrega.Token}";
        var mensagem = $"Olá, {E.Destinatario.Split(' ')[0]}! Acompanhe seu pedido {Id} aqui: {Link}\nNa entrega, informe o código {Entrega.Codigo}.";
        WhatsApp = $"https://wa.me/55{E.Telefone}?text={Uri.EscapeDataString(mensagem)}";
    }

    private async Task<IActionResult> AcaoAsync(Task acao, string sucesso) => Concluir(await Tentar(acao), sucesso, Aqui);

    public Task<IActionResult> OnPostProntaAsync(bool pronta, CancellationToken ct) => AcaoAsync(Api.MarcarProntaAsync(Id, pronta, ct), pronta ? "Pedido pronto para sair." : "Pedido voltou para a cozinha.");
    public Task<IActionResult> OnPostDesfazerSaidaAsync(CancellationToken ct) => AcaoAsync(Api.DesfazerSaidaAsync(Id, ct), "Saída desfeita.");
    public Task<IActionResult> OnPostEntregueAsync(string? codigo, CancellationToken ct) => AcaoAsync(Api.ConfirmarEntregaAsync(Id, new ConfirmarEntrega(Id, codigo), ct), "Entrega confirmada.");
    public Task<IActionResult> OnPostNaoEntregueAsync(string motivo, CancellationToken ct) => AcaoAsync(Api.NaoEntregueAsync(Id, new RegistrarNaoEntregue(Id, motivo ?? ""), ct), "Registrado. Decida se o pedido sai de novo ou é cancelado.");
    public Task<IActionResult> OnPostReenviarAsync(CancellationToken ct) => AcaoAsync(Api.ReenviarEntregaAsync(Id, ct), "Pedido aguardando nova saída.");
    public Task<IActionResult> OnPostCancelarPedidoAsync(string motivo, bool devolver, CancellationToken ct) =>
        AcaoAsync(Api.CancelarEntregaAsync(Id, new CancelarEntrega(Id, motivo ?? "", devolver), ct), devolver ? "Pedido cancelado e itens devolvidos ao estoque." : "Pedido cancelado.");
}

public sealed class EntregadoresModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty] public SalvarEntregador Dados { get; set; } = null!;
    public IReadOnlyList<EntregadorDto> Lista { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        Lista = await Api.EntregadoresAsync(ct);
        Dados = Lista.FirstOrDefault(e => e.Id == id) is { } e ? new(e.Id, e.Nome, e.Telefone ?? "", e.Veiculo, e.Placa, e.ValorEntrega, e.Login, null, e.Ativo) : new(null, "", "", Veiculo.MOTO, null, 0, "", null);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarAsync(Dados, ct)))) { Avisar($"{Dados.Nome} salvo."); return Redirect("/Entregas/Entregadores"); }
        Lista = await Api.EntregadoresAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostTurnoAsync(long id, bool iniciar, CancellationToken ct) =>
        Concluir(await Tentar(iniciar ? Api.IniciarTurnoAsync(id, ct) : Api.EncerrarTurnoAsync(id, ct)), iniciar ? "Turno iniciado." : "Turno encerrado.", "/Entregas/Entregadores");
}

public sealed class AcertoModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    public AcertoPendente Acerto { get; private set; } = null!;
    public IReadOnlyList<MeioPagamentoDto> Meios { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Acerto = await Api.AcertoAsync(Id, ct);
        Meios = [.. (await Api.MeiosAsync(ct)).Where(m => m.Ativo)];
    }

    public async Task<IActionResult> OnPostAsync(List<long> pedidos, Dictionary<long, long> meio, decimal adicional, bool pagarDoCaixa, DateOnly? vencimento, long? meioRepasse, Guid chave, CancellationToken ct)
    {
        if (!ModelState.IsValid) { TempData["Erro"] = "Confira os valores informados."; return Redirect($"/Entregas/Acerto/{Id}"); }
        var pagamentos = pedidos.Where(meio.ContainsKey).Select(p => new PagamentoAcerto(p, meio[p])).ToList();
        var feito = await Tentar(Api.FecharAcertoAsync(Id, new FecharAcerto(Id, pedidos, pagamentos, adicional, pagarDoCaixa, pagarDoCaixa ? null : vencimento, pagarDoCaixa ? null : meioRepasse, chave), ct));
        return Concluir(feito, feito.Sucesso ? $"Acerto fechado: {feito.Valor.Recebido.Moeda()} recebidos e {feito.Valor.Repasse.Moeda()} para o entregador." : "", feito.Sucesso ? "/Entregas/Entregadores" : $"/Entregas/Acerto/{Id}");
    }
}

public sealed class AreaEntregaModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty] public decimal? Latitude { get; set; }
    [BindProperty] public decimal? Longitude { get; set; }
    [BindProperty] public List<FaixaEntrega> Faixas { get; set; } = [];
    public LojaMapa Loja { get; private set; } = null!;
    public string? Cep { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        await CarregarAsync(ct);
        var area = await Api.AreaEntregaAsync(ct);
        (Latitude, Longitude, Faixas) = (area.Latitude, area.Longitude, [.. area.Faixas]);
        if (Faixas.Count == 0) Faixas.Add(new FaixaEntrega(3, 0, 40));
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarAreaEntregaAsync(new AreaEntrega(Latitude, Longitude, Faixas), ct)))) { Avisar("Área e taxas salvas."); return Redirect("/Entregas/Area"); }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Loja = (await Api.MapaEntregasAsync(ct)).Loja;
        Cep = (await Api.ParametrosAsync(ct)).Cep;
    }
}

public sealed class HistoricoEntregasModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    [BindProperty(SupportsGet = true)] public StatusEntrega? Status { get; set; }
    [BindProperty(SupportsGet = true)] public long? Entregador { get; set; }
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    public Pagina<EntregaResumo> Lista { get; private set; } = null!;
    public List<SelectListItem> Entregadores { get; private set; } = [];

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        (De, Ate) = (De ?? Formatos.Hoje.AddDays(-6), Ate ?? Formatos.Hoje);
        Lista = await Api.EntregasAsync(De, Ate, Status, Entregador, Busca, Math.Max(pagina, 1), ct);
        Entregadores = Opcoes(await Api.EntregadoresAsync(ct), e => e.Id, e => e.Nome);
    }
}
