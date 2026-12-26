using CashFood.Application.Caixas;
using CashFood.Domain.Cozinha;

namespace CashFood.Application.Relatorios;

public enum PeriodoPainel { HOJE, SETE_DIAS, QUATRO_SEMANAS }

/// <summary>
/// Recorte de datas do painel. A comparação recua sempre semanas inteiras e para na mesma hora de agora:
/// uma sexta às 15h se compara com sextas às 15h, e não com dias completos.
/// </summary>
/// <param name="Passo">Dias entre uma janela e a anterior.</param>
/// <param name="Anteriores">Quantas janelas anteriores entram na comparação.</param>
public sealed record RecortePainel(DateOnly Inicio, DateOnly Hoje, int Passo, int Anteriores)
{
    public int Dias => Hoje.DayNumber - Inicio.DayNumber + 1;

    public static RecortePainel De(PeriodoPainel periodo, DateOnly hoje) => periodo switch
    {
        PeriodoPainel.SETE_DIAS => new(hoje.AddDays(-6), hoje, 7, 1),
        PeriodoPainel.QUATRO_SEMANAS => new(hoje.AddDays(-27), hoje, 28, 1),
        _ => new(hoje, hoje, 7, 4)
    };
}

/// <summary>Vendas de uma janela de datas. Na comparação do dia, é a média das janelas anteriores; por isso as contagens são decimais.</summary>
public sealed class VendasPainel
{
    /// <summary>0 é a janela atual; 1 em diante, as anteriores.</summary>
    public int Recuo { get; init; }
    public decimal Faturamento { get; init; }
    /// <summary>Até o fim do último dia, e não só até a hora atual.</summary>
    public decimal FaturamentoInteiro { get; init; }
    public decimal Vendas { get; init; }
    public decimal Pessoas { get; init; }
    public decimal Custo { get; init; }
    public decimal Minutos { get; init; }
    public decimal Dias { get; init; }
    public decimal DiasInteiro { get; init; }
    /// <summary>Vendas por entrega: entram no faturamento, mas não ocupam mesa nem contam pessoas.</summary>
    public decimal Entregas { get; init; }
    public decimal FaturamentoEntregas { get; init; }
    public decimal TaxasEntrega { get; init; }
    public decimal Cancelado { get; init; }
    public decimal ItensCancelados { get; init; }
    /// <summary>O histórico alcança o começo da janela. Sem isso, um mês com dois dias de dados pareceria um mês ruim.</summary>
    public bool Coberta { get; init; }

    public decimal Mesas => Vendas - Entregas;
    /// <summary>Faturamento dos produtos. A taxa de entrega paga o entregador e distorceria o custo da comida.</summary>
    public decimal Produtos => Faturamento - TaxasEntrega;
    public decimal? GastoPorPessoa => Dividir(Faturamento - FaturamentoEntregas, Pessoas);
    public decimal? GastoPorMesa => Dividir(Faturamento - FaturamentoEntregas, Mesas);
    public decimal? Permanencia => Dividir(Minutos, Mesas);
    public decimal? Cmv => Dividir(Custo * 100, Produtos);
    /// <summary>Parte do valor lançado que foi cancelada.</summary>
    public decimal? TaxaCancelamento => Dividir(Cancelado * 100, Faturamento + Cancelado);

    /// <summary>Média das janelas em que a casa funcionou. Nulo sem histórico suficiente.</summary>
    public static VendasPainel? Media(IEnumerable<VendasPainel> janelas)
    {
        var com = janelas.Where(j => j.Coberta && j.FaturamentoInteiro > 0).ToList();
        if (com.Count == 0) return null;
        return new VendasPainel
        {
            Recuo = 1, Coberta = true, Faturamento = com.Average(j => j.Faturamento), FaturamentoInteiro = com.Average(j => j.FaturamentoInteiro), Vendas = com.Average(j => j.Vendas),
            Pessoas = com.Average(j => j.Pessoas), Custo = com.Average(j => j.Custo), Minutos = com.Average(j => j.Minutos), Dias = com.Average(j => j.Dias),
            DiasInteiro = com.Average(j => j.DiasInteiro), Entregas = com.Average(j => j.Entregas), FaturamentoEntregas = com.Average(j => j.FaturamentoEntregas),
            TaxasEntrega = com.Average(j => j.TaxasEntrega), Cancelado = com.Average(j => j.Cancelado), ItensCancelados = com.Average(j => j.ItensCancelados)
        };
    }

    private static decimal? Dividir(decimal a, decimal b) => b > 0 ? a / b : null;
}

/// <summary>Faturamento da hora em que a mesa fechou. Fora do dia de hoje, é a média por dia de funcionamento.</summary>
public sealed class HoraPainel
{
    public int Hora { get; init; }
    public decimal Atual { get; init; }
    public decimal Anterior { get; init; }
}

/// <summary>Média de pessoas que chegaram em cada hora, por dia da semana (1 é segunda).</summary>
public sealed class ChegadaPainel
{
    public int Dia { get; init; }
    public int Hora { get; init; }
    public decimal Pessoas { get; init; }
}

public sealed class SalaoPainel
{
    public int MesasOcupadas { get; init; }
    public int MesasTotal { get; init; }
    public int PessoasSentadas { get; init; }
    public int Lugares { get; init; }
    public int ContasPedidas { get; init; }
    public decimal EmAberto { get; init; }
}

public sealed class PagamentoPainel
{
    public TipoMeioPagamento Tipo { get; init; }
    public decimal Total { get; init; }
    public decimal Taxas { get; init; }
}

public sealed class TurnosPainel
{
    public int Fechados { get; init; }
    public decimal Diferenca { get; init; }
    public int AConferir { get; init; }
}

public sealed record CaixaPainel(DateTime? AbertoEm, string? Usuario, decimal DinheiroEsperado, TurnosPainel Turnos);

public sealed class ClientesPainel
{
    public int VendasIdentificadas { get; init; }
    public int Clientes { get; init; }
    /// <summary>Clientes do período com duas visitas ou mais em todo o histórico.</summary>
    public int Voltaram { get; init; }
}

public sealed class CozinhaPainel
{
    public decimal CmvAlvo { get; init; }
    /// <summary>Só pratos e combos: a meta não serve para revenda, como refrigerantes.</summary>
    public int PratosAcimaDaMeta { get; init; }
    public int ProdutosSemVenda { get; init; }
    public int Producoes { get; init; }
    public decimal CustoProduzido { get; init; }
    /// <summary>Rendimento real ÷ previsto, em porcentagem.</summary>
    public decimal? Rendimento { get; init; }
}

public sealed class EstoquePainel
{
    public decimal Valor { get; init; }
    public decimal ConsumoPorDia { get; init; }
    public decimal Perdas { get; init; }
    public int AbaixoMinimo { get; init; }
    public decimal? DiasCobertura => ConsumoPorDia > 0 ? Valor / ConsumoPorDia : null;
}

public sealed class ReposicaoPainel
{
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public UnidadeMedida Unidade { get; init; }
    public decimal Saldo { get; init; }
    public decimal Minimo { get; init; }
    /// <summary>No ritmo de consumo dos últimos 28 dias. Nulo quando não houve consumo.</summary>
    public decimal? DiasRestantes { get; init; }
}

public sealed class FinanceiroPainel
{
    public decimal Saldo { get; init; }
    public decimal PagarVencido { get; init; }
    public decimal PagarSeteDias { get; init; }
    public decimal ReceberVencido { get; init; }
    public decimal ReceberSeteDias { get; init; }
    public int NotasPendentes { get; init; }
    public int ExtratoPendente { get; init; }
    /// <summary>Saldo depois de tudo o que vence até o sétimo dia. O que está vencido a receber fica de fora, porque pode não entrar.</summary>
    public decimal Previsto => Saldo - PagarVencido - PagarSeteDias + ReceberSeteDias;
}

public sealed record ItemCardapio(string Produto, decimal Quantidade, decimal MargemUnitaria, ClasseCardapio Classe);

public sealed record Painel(PeriodoPainel Periodo, DateTime GeradoEm, VendasPainel Vendas, VendasPainel? Comparacao, IReadOnlyList<HoraPainel> Horas, IReadOnlyList<FaturamentoDia> Dias,
    IReadOnlyList<ChegadaPainel> Chegadas, IReadOnlyList<RankingProduto> MaisVendidos, IReadOnlyList<ItemCardapio> Cardapio, SalaoPainel Salao, CaixaPainel Caixa,
    IReadOnlyList<PagamentoPainel> Pagamentos, ClientesPainel Clientes, CozinhaPainel Cozinha, EstoquePainel Estoque, IReadOnlyList<ReposicaoPainel> Reposicao, FinanceiroPainel Financeiro,
    EntregasPainel? Entregas = null)
{
    /// <summary>Vezes que cada mesa foi usada por dia de funcionamento.</summary>
    public decimal? Giro => Girar(Vendas);
    public decimal? GiroAnterior => Comparacao is null ? null : Girar(Comparacao);
    private decimal? Girar(VendasPainel v) => Salao.MesasTotal > 0 && v.Dias > 0 ? v.Mesas / Salao.MesasTotal / v.Dias : null;
}

public interface IPainelRepository
{
    Task<IReadOnlyList<VendasPainel>> VendasAsync(RecortePainel r, CancellationToken ct);
    /// <summary>Somas por hora, ainda sem dividir pelos dias.</summary>
    Task<IReadOnlyList<HoraPainel>> HorasAsync(RecortePainel r, CancellationToken ct);
    Task<IReadOnlyList<ChegadaPainel>> ChegadasAsync(DateOnly hoje, CancellationToken ct);
    Task<SalaoPainel> SalaoAsync(CancellationToken ct);
    Task<IReadOnlyList<PagamentoPainel>> PagamentosAsync(DateOnly inicio, CancellationToken ct);
    Task<TurnosPainel> TurnosAsync(DateOnly inicio, CancellationToken ct);
    Task<ClientesPainel> ClientesAsync(DateOnly inicio, CancellationToken ct);
    Task<CozinhaPainel> CozinhaAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct);
    Task<EstoquePainel> EstoqueAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct);
    Task<IReadOnlyList<ReposicaoPainel>> ReposicaoAsync(DateOnly hoje, int limite, CancellationToken ct);
    Task<FinanceiroPainel> FinanceiroAsync(DateOnly hoje, CancellationToken ct);
}

public sealed record ObterPainel(PeriodoPainel Periodo = PeriodoPainel.HOJE) : IQuery<Painel>;

public sealed class ObterPainelValidator : AbstractValidator<ObterPainel>
{
    public ObterPainelValidator() => RuleFor(q => q.Periodo).IsInEnum();
}

/// <summary>RF_S9.</summary>
public sealed class PainelHandler(IPainelRepository painel, IRelatorioRepository relatorios, ICaixaRepository caixas, IIndicadoresEntregaRepository entregas, IRelogio relogio)
    : IRequestHandler<ObterPainel, Resultado<Painel>>
{
    public async Task<Resultado<Painel>> Handle(ObterPainel q, CancellationToken ct)
    {
        var hoje = relogio.Hoje;
        var r = RecortePainel.De(q.Periodo, hoje);
        var janelas = await painel.VendasAsync(r, ct);
        var atual = janelas.Single(j => j.Recuo == 0);
        var anteriores = janelas.Where(j => j.Recuo > 0).ToList();
        var comparacao = VendasPainel.Media(anteriores);

        // Hoje mostra o valor cheio de cada hora; períodos maiores, a média por dia de funcionamento.
        var diasAtual = q.Periodo == PeriodoPainel.HOJE ? 1 : Math.Max(atual.Dias, 1);
        var diasAnterior = Math.Max(anteriores.Sum(j => j.DiasInteiro), 1);
        var horas = (await painel.HorasAsync(r, ct)).Select(h => new HoraPainel { Hora = h.Hora, Atual = h.Atual / diasAtual, Anterior = comparacao is null ? 0 : h.Anterior / diasAnterior }).ToList();

        // O cardápio usa sempre quatro semanas: com um dia de vendas, a classificação seria ruído.
        var ranking = await relatorios.RankingAsync(hoje.AddDays(-27), hoje, OrdemRanking.FATURAMENTO, 500, ct);
        var classes = EngenhariaCardapio.Classificar([.. ranking.Select(p => new DesempenhoProduto(p.Categoria, p.Quantidade, p.Faturamento, p.Custo))]);
        var cardapio = ranking.Select((p, i) => new ItemCardapio(p.Produto, p.Quantidade, p.Lucro / p.Quantidade, classes[i])).ToList();

        var aberto = await caixas.IdAbertoAsync(ct) is { } id ? await caixas.ObterAsync(id, ct) : null;
        var caixa = new CaixaPainel(aberto?.Caixa.AbertoEm, aberto?.Caixa.Usuario, aberto?.DinheiroEsperado ?? 0, await painel.TurnosAsync(r.Inicio, ct));

        return new Painel(q.Periodo, relogio.Agora.UtcDateTime, atual, comparacao, horas,
            await relatorios.FaturamentoAsync(hoje.AddDays(q.Periodo == PeriodoPainel.QUATRO_SEMANAS ? -27 : -13), hoje, ct),
            await painel.ChegadasAsync(hoje, ct), await relatorios.RankingAsync(r.Inicio, hoje, OrdemRanking.FATURAMENTO, 6, ct), cardapio,
            await painel.SalaoAsync(ct), caixa, await painel.PagamentosAsync(r.Inicio, ct), await painel.ClientesAsync(r.Inicio, ct),
            await painel.CozinhaAsync(r.Inicio, hoje, ct), await painel.EstoqueAsync(r.Inicio, hoje, ct), await painel.ReposicaoAsync(hoje, 5, ct), await painel.FinanceiroAsync(hoje, ct),
            await entregas.PainelAsync(r.Inicio, hoje, ct));
    }
}
