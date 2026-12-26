namespace CashFood.Application.Relatorios;

public enum OrdemRanking { QUANTIDADE, FATURAMENTO, MARGEM }

public sealed class RankingProduto
{
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public string Grupo { get; init; } = "";
    public string Categoria { get; init; } = "";
    public decimal Quantidade { get; init; }
    public int Vendas { get; init; }
    public decimal Faturamento { get; init; }
    public decimal Custo { get; init; }
    public decimal Lucro => Faturamento - Custo;
    public decimal Margem => Faturamento > 0 ? Lucro / Faturamento * 100 : 0;
}

public sealed class FluxoDia
{
    public DateOnly Dia { get; init; }
    public decimal Entradas { get; init; }
    public decimal Saidas { get; init; }
    public decimal EntradasPrevistas { get; init; }
    public decimal SaidasPrevistas { get; init; }
}

public sealed record FluxoCaixa(decimal SaldoAnterior, IReadOnlyList<FluxoDia> Dias);

public sealed class FaturamentoDia
{
    public DateOnly Dia { get; init; }
    public int Vendas { get; init; }
    public int Pessoas { get; init; }
    public decimal Faturamento { get; init; }
    public decimal Custo { get; init; }
    /// <summary>Parte das vendas que foi para entrega, e o que ela faturou com a taxa.</summary>
    public int Entregas { get; init; }
    public decimal FaturamentoEntregas { get; init; }
    public decimal TaxasEntrega { get; init; }
}

public sealed class RegiaoClientes
{
    public string Uf { get; init; } = "";
    public string Cidade { get; init; } = "";
    public string Bairro { get; init; } = "";
    public int Clientes { get; init; }
    public int Vendas { get; init; }
    public decimal Faturamento { get; init; }
}

public interface IRelatorioRepository
{
    Task<IReadOnlyList<RankingProduto>> RankingAsync(DateOnly de, DateOnly ate, OrdemRanking ordem, int limite, CancellationToken ct);
    Task<FluxoCaixa> FluxoAsync(DateOnly de, DateOnly ate, long? contaId, CancellationToken ct);
    Task<IReadOnlyList<FaturamentoDia>> FaturamentoAsync(DateOnly de, DateOnly ate, CancellationToken ct);
    Task<IReadOnlyList<RegiaoClientes>> MapaClientesAsync(DateOnly de, DateOnly ate, CancellationToken ct);
}

public interface IPeriodo
{
    DateOnly De { get; }
    DateOnly Ate { get; }
}

public sealed record RelatorioRanking(DateOnly De, DateOnly Ate, OrdemRanking Ordem = OrdemRanking.QUANTIDADE, int Limite = 50) : IQuery<IReadOnlyList<RankingProduto>>, IPeriodo;
public sealed record RelatorioFluxoCaixa(DateOnly De, DateOnly Ate, long? ContaCorrenteId = null) : IQuery<FluxoCaixa>, IPeriodo;
public sealed record RelatorioFaturamento(DateOnly De, DateOnly Ate) : IQuery<IReadOnlyList<FaturamentoDia>>, IPeriodo;
public sealed record RelatorioMapaClientes(DateOnly De, DateOnly Ate) : IQuery<IReadOnlyList<RegiaoClientes>>, IPeriodo;

public abstract class PeriodoValidator<T> : AbstractValidator<T> where T : IPeriodo
{
    protected PeriodoValidator()
    {
        RuleFor(q => q.Ate).GreaterThanOrEqualTo(q => q.De).WithMessage("A data final deve ser igual ou posterior à inicial.");
        RuleFor(q => q).Must(q => q.Ate.DayNumber - q.De.DayNumber <= 366).WithName("Periodo").WithMessage("O período máximo é de um ano.");
    }
}

public sealed class RelatorioRankingValidator : PeriodoValidator<RelatorioRanking>;
public sealed class RelatorioFluxoCaixaValidator : PeriodoValidator<RelatorioFluxoCaixa>;
public sealed class RelatorioFaturamentoValidator : PeriodoValidator<RelatorioFaturamento>;
public sealed class RelatorioMapaClientesValidator : PeriodoValidator<RelatorioMapaClientes>;

public sealed class RelatorioHandlers(IRelatorioRepository relatorios) :
    IRequestHandler<RelatorioRanking, Resultado<IReadOnlyList<RankingProduto>>>,
    IRequestHandler<RelatorioFluxoCaixa, Resultado<FluxoCaixa>>,
    IRequestHandler<RelatorioFaturamento, Resultado<IReadOnlyList<FaturamentoDia>>>,
    IRequestHandler<RelatorioMapaClientes, Resultado<IReadOnlyList<RegiaoClientes>>>
{
    public async Task<Resultado<IReadOnlyList<RankingProduto>>> Handle(RelatorioRanking q, CancellationToken ct) =>
        Resultado.De(await relatorios.RankingAsync(q.De, q.Ate, q.Ordem, Math.Clamp(q.Limite, 1, 500), ct));

    public async Task<Resultado<FluxoCaixa>> Handle(RelatorioFluxoCaixa q, CancellationToken ct) => await relatorios.FluxoAsync(q.De, q.Ate, q.ContaCorrenteId, ct);

    public async Task<Resultado<IReadOnlyList<FaturamentoDia>>> Handle(RelatorioFaturamento q, CancellationToken ct) =>
        Resultado.De(await relatorios.FaturamentoAsync(q.De, q.Ate, ct));

    public async Task<Resultado<IReadOnlyList<RegiaoClientes>>> Handle(RelatorioMapaClientes q, CancellationToken ct) =>
        Resultado.De(await relatorios.MapaClientesAsync(q.De, q.Ate, ct));
}
