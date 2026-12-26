using CashFood.Application.Caixas;
using CashFood.Application.Financeiro;
using CashFood.Application.Relatorios;
using CashFood.Application.Vendas;
using CashFood.API.Comum;
using CashFood.Application.Comum;
using CashFood.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.API.Controllers;

/// <summary>RF_F12 a RF_F17, RF_F19 e RF_F20.</summary>
[Route("api/v1/salao")]
public sealed class SalaoController(ISender m) : ApiController(m)
{
    [HttpGet("mesas")] public Task<ActionResult<IReadOnlyList<MesaMapa>>> Mapa(CancellationToken ct) => Enviar(new ObterMapaMesas(), ct);
    [HttpPost("mesas/{mesaId:long}/abrir")] public Task<ActionResult<long>> Abrir(long mesaId, AbrirMesa c, CancellationToken ct) => Enviar(c with { MesaId = mesaId }, ct);

    [HttpGet("vendas/{id:long}")] public Task<ActionResult<VendaDto>> Obter(long id, CancellationToken ct) => Enviar(new ObterVenda(id), ct);
    [HttpPost("vendas/{id:long}/itens")] public Task<ActionResult<Nada>> Registrar(long id, RegistrarConsumo c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPut("vendas/{id:long}/itens/{itemId:long}/quantidade")]
    public Task<ActionResult<Nada>> Quantidade(long id, long itemId, [FromBody] decimal quantidade, CancellationToken ct) => Enviar(new AlterarQuantidadeItem(id, itemId, quantidade), ct);
    [HttpDelete("vendas/{id:long}/itens/{itemId:long}")] public Task<ActionResult<Nada>> Cancelar(long id, long itemId, CancellationToken ct) => Enviar(new CancelarItem(id, itemId), ct);
    [HttpPost("vendas/{id:long}/itens/{itemId:long}/transferir")]
    public Task<ActionResult<Nada>> TransferirItem(long id, long itemId, TransferirItem c, CancellationToken ct) => Enviar(c with { VendaId = id, ItemId = itemId }, ct);
    [HttpPost("vendas/{id:long}/transferir")] public Task<ActionResult<Nada>> TransferirMesa(long id, TransferirMesa c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPut("vendas/{id:long}/cliente")] public Task<ActionResult<Nada>> Cliente(long id, IdentificarCliente c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPut("vendas/{id:long}/conta-solicitada")] public Task<ActionResult<Nada>> Conta(long id, [FromBody] bool solicitada, CancellationToken ct) => Enviar(new SolicitarConta(id, solicitada), ct);

    /// <summary>Pagamento parcial por itens, avulso por valor, ou do saldo inteiro. Quitando o saldo, a mesa fecha.</summary>
    [HttpPost("vendas/{id:long}/pagamentos")] public Task<ActionResult<PagamentoRealizado>> Pagar(long id, RegistrarPagamento c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPost("vendas/{id:long}/fechar")] public Task<ActionResult<Nada>> Fechar(long id, CancellationToken ct) => Enviar(new FecharMesa(id), ct);
}

/// <summary>RF_F9, RF_F10, RF_F11 e RF_F21.</summary>
public sealed class CaixaController(ISender m) : ApiController(m)
{
    /// <summary>Turno aberto, ou 204 quando não há caixa aberto.</summary>
    [HttpGet("atual")] public Task<ActionResult<CaixaDto?>> Atual(CancellationToken ct) => Enviar(new ObterCaixaAtual(), ct);
    [HttpGet, Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Pagina<CaixaResumo>>> Listar(CancellationToken ct, int pagina = 1, int tamanho = 30) => Enviar(new ListarCaixas(Pagina(pagina, tamanho)), ct);
    [HttpGet("{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<CaixaDto>> Obter(long id, CancellationToken ct) => Enviar(new ObterCaixa(id), ct);
    [HttpPost("abrir")] public Task<ActionResult<long>> Abrir(AbrirCaixa c, CancellationToken ct) => Enviar(c, ct);
    [HttpPost("fechar")] public Task<ActionResult<CaixaDto>> Fechar(FecharCaixa c, CancellationToken ct) => Enviar(c, ct);
    [HttpPost("movimentos"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Movimentar(MovimentarCaixa c, CancellationToken ct) => Enviar(c, ct);
    [HttpPost("{id:long}/conferir"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Conferir(long id, CancellationToken ct) => Enviar(new ConciliarCaixa(id), ct);
}

/// <summary>RF_F1 a RF_F4, RF_S5 e RF_S6.</summary>
public sealed class TitulosController(ISender m) : ApiController(m)
{
    [HttpGet, Authorize(Roles = Perfis.Gerencia)]
    public Task<ActionResult<ListaTitulos>> Listar([FromQuery] TipoTitulo tipo, StatusTitulo? status, long? contaCorrenteId, string? busca, DateOnly? de, DateOnly? ate, CancellationToken ct,
        int pagina = 1, int tamanho = 50) => Enviar(new ListarTitulos(new FiltroTitulo(tipo, status, contaCorrenteId, busca, de, ate), Pagina(pagina, tamanho)), ct);
    [HttpPost, Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<int>> Lancar(LancarTitulo c, CancellationToken ct) => Enviar(c, ct);
    [HttpPost("{id:long}/quitar")] public Task<ActionResult<Nada>> Quitar(long id, QuitarTitulo c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpPost("{id:long}/cancelar"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Cancelar(long id, CancellationToken ct) => Enviar(new CancelarTitulo(id), ct);
    [HttpDelete("{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> Excluir(long id, CancellationToken ct) => Enviar(new ExcluirTitulo(id), ct);
}

/// <summary>RF_S1 a RF_S4 e o painel inicial.</summary>
[Authorize(Roles = Perfis.Gerencia)]
public sealed class RelatoriosController(ISender m) : ApiController(m)
{
    [HttpGet("painel")] public Task<ActionResult<Painel>> Painel(CancellationToken ct, PeriodoPainel periodo = PeriodoPainel.HOJE) => Enviar(new ObterPainel(periodo), ct);
    [HttpGet("ranking")] public Task<ActionResult<IReadOnlyList<RankingProduto>>> Ranking(DateOnly de, DateOnly ate, CancellationToken ct, OrdemRanking ordem = OrdemRanking.QUANTIDADE, int limite = 50) =>
        Enviar(new RelatorioRanking(de, ate, ordem, limite), ct);
    [HttpGet("fluxo-caixa")] public Task<ActionResult<FluxoCaixa>> Fluxo(DateOnly de, DateOnly ate, long? contaCorrenteId, CancellationToken ct) => Enviar(new RelatorioFluxoCaixa(de, ate, contaCorrenteId), ct);
    [HttpGet("faturamento")] public Task<ActionResult<IReadOnlyList<FaturamentoDia>>> Faturamento(DateOnly de, DateOnly ate, CancellationToken ct) => Enviar(new RelatorioFaturamento(de, ate), ct);
    /// <summary>RF_S11: prazo, tempo por etapa, produtividade e custo das entregas.</summary>
    [HttpGet("entregas")] public Task<ActionResult<RelatorioEntregasDto>> Entregas(DateOnly de, DateOnly ate, CancellationToken ct) => Enviar(new RelatorioEntregas(de, ate), ct);
    [HttpGet("mapa-clientes")] public Task<ActionResult<IReadOnlyList<RegiaoClientes>>> Mapa(DateOnly de, DateOnly ate, CancellationToken ct) => Enviar(new RelatorioMapaClientes(de, ate), ct);
}
