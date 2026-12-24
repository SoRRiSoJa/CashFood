using CashFood.Application.Financeiro;
using CashFood.Domain.Financeiro;

namespace CashFood.Application.Caixas;

public sealed class CaixaResumo
{
    public long Id { get; init; }
    public string Usuario { get; init; } = "";
    public DateTime AbertoEm { get; init; }
    public DateTime? FechadoEm { get; init; }
    public decimal ValorInicial { get; init; }
    public decimal? ValorInformado { get; init; }
    public decimal? ValorEsperado { get; init; }
    public string Status { get; init; } = "";
    public decimal? Diferenca => ValorInformado - ValorEsperado;
}

public sealed class TotalMeio
{
    public string MeioPagamento { get; init; } = "";
    public TipoMeioPagamento Tipo { get; init; }
    public int Quantidade { get; init; }
    public decimal Total { get; init; }
    public decimal Taxas { get; init; }
}

public sealed class MovimentoCaixaDto
{
    public TipoMovimentoCaixa Tipo { get; init; }
    public decimal Valor { get; init; }
    public string Observacao { get; init; } = "";
    public string Usuario { get; init; } = "";
    public DateTime Data { get; init; }
}

/// <summary>Conferência do turno: vendas por forma de pagamento e dinheiro esperado na gaveta.</summary>
public sealed record CaixaDto(CaixaResumo Caixa, IReadOnlyList<TotalMeio> Recebimentos, IReadOnlyList<MovimentoCaixaDto> Movimentos)
{
    public decimal TotalRecebido => Recebimentos.Sum(r => r.Total);
    public decimal Suprimentos => Movimentos.Where(m => m.Tipo == TipoMovimentoCaixa.SUPRIMENTO).Sum(m => m.Valor);
    public decimal Sangrias => Movimentos.Where(m => m.Tipo == TipoMovimentoCaixa.SANGRIA).Sum(m => m.Valor);
    public decimal DinheiroEsperado => Caixa.ValorInicial + Suprimentos - Sangrias
        + Recebimentos.Where(r => r.Tipo == TipoMeioPagamento.DINHEIRO).Sum(r => r.Total);
}

public sealed record CaixaAberto(long Id, long ContaCorrenteId);

public interface ICaixaRepository
{
    /// <summary>Caixa do turno. Bloqueia o fechamento até o fim da transação; <paramref name="exclusivo"/> bloqueia também novos lançamentos.</summary>
    Task<CaixaAberto?> AbertoAsync(bool exclusivo, CancellationToken ct);
    Task<long?> IdAbertoAsync(CancellationToken ct);
    /// <summary>Conta de caixa e meio em dinheiro usados nos lançamentos da gaveta.</summary>
    Task<(long ContaId, long MeioDinheiroId)?> ContaCaixaAsync(CancellationToken ct);
    Task<long> AbrirAsync(long contaId, decimal valorInicial, CancellationToken ct);
    Task FecharAsync(long id, decimal? informado, decimal esperado, CancellationToken ct);
    Task<bool> ConciliarAsync(long id, CancellationToken ct);
    Task RegistrarMovimentoAsync(long caixaId, TipoMovimentoCaixa tipo, decimal valor, string observacao, long tituloId, CancellationToken ct);
    Task<CaixaDto?> ObterAsync(long id, CancellationToken ct);
    Task<Pagina<CaixaResumo>> ListarAsync(Paginacao pagina, CancellationToken ct);
}

/// <summary>Turno aberto. O valor é nulo quando não há caixa aberto.</summary>
public sealed record ObterCaixaAtual : IQuery<CaixaDto?>;
public sealed record ObterCaixa(long Id) : IQuery<CaixaDto>;
public sealed record ListarCaixas(Paginacao Pagina) : IQuery<Pagina<CaixaResumo>>;
public sealed record AbrirCaixa(decimal ValorInicial) : ICommand<long>;
public sealed record MovimentarCaixa(TipoMovimentoCaixa Tipo, decimal Valor, string Descricao, Guid? ChaveIdempotencia = null) : ICommand<Nada>, IIdempotente;
public sealed record FecharCaixa(decimal ValorInformado) : ICommand<CaixaDto>;
public sealed record ConciliarCaixa(long Id) : ICommand<Nada>;

public sealed class AbrirCaixaValidator : AbstractValidator<AbrirCaixa>
{
    public AbrirCaixaValidator() => RuleFor(c => c.ValorInicial).GreaterThanOrEqualTo(0);
}

public sealed class MovimentarCaixaValidator : AbstractValidator<MovimentarCaixa>
{
    public MovimentarCaixaValidator()
    {
        RuleFor(c => c.Tipo).IsInEnum();
        RuleFor(c => c.Valor).GreaterThan(0);
        RuleFor(c => c.Descricao).NotEmpty().Length(3, 180);
    }
}

public sealed class FecharCaixaValidator : AbstractValidator<FecharCaixa>
{
    public FecharCaixaValidator() => RuleFor(c => c.ValorInformado).GreaterThanOrEqualTo(0);
}

public sealed class CaixaHandlers(ICaixaRepository caixas, ITituloRepository titulos, IRelogio relogio) :
    IRequestHandler<ObterCaixaAtual, Resultado<CaixaDto?>>,
    IRequestHandler<ObterCaixa, Resultado<CaixaDto>>,
    IRequestHandler<ListarCaixas, Resultado<Pagina<CaixaResumo>>>,
    IRequestHandler<AbrirCaixa, Resultado<long>>,
    IRequestHandler<MovimentarCaixa, Resultado<Nada>>,
    IRequestHandler<FecharCaixa, Resultado<CaixaDto>>,
    IRequestHandler<ConciliarCaixa, Resultado<Nada>>
{
    public static readonly Erro SemCaixa = Erro.Regra("caixa_fechado", "Abra o caixa antes de continuar.");

    public async Task<Resultado<CaixaDto?>> Handle(ObterCaixaAtual q, CancellationToken ct) =>
        await caixas.IdAbertoAsync(ct) is { } id ? await caixas.ObterAsync(id, ct) : (CaixaDto?)null;

    public async Task<Resultado<CaixaDto>> Handle(ObterCaixa q, CancellationToken ct) => await caixas.ObterAsync(q.Id, ct) is { } c ? c : Erro.NaoEncontrado("Caixa");

    public async Task<Resultado<Pagina<CaixaResumo>>> Handle(ListarCaixas q, CancellationToken ct) => await caixas.ListarAsync(q.Pagina, ct);

    /// <summary>RF_F9: encerra o turno anterior, se houver, e abre outro.</summary>
    public async Task<Resultado<long>> Handle(AbrirCaixa c, CancellationToken ct)
    {
        if (await caixas.ContaCaixaAsync(ct) is not { } conta)
            return Erro.Regra("sem_conta_caixa", "Cadastre uma conta marcada como caixa, com um meio de pagamento em dinheiro.");
        if (await caixas.AbertoAsync(exclusivo: true, ct) is { } anterior)
        {
            var resumo = await caixas.ObterAsync(anterior.Id, ct);
            await caixas.FecharAsync(anterior.Id, null, resumo!.DinheiroEsperado, ct);
        }
        return await caixas.AbrirAsync(conta.ContaId, c.ValorInicial, ct);
    }

    /// <summary>RF_F10 (suprimento) e RF_F11 (sangria).</summary>
    public async Task<Resultado<Nada>> Handle(MovimentarCaixa c, CancellationToken ct)
    {
        if (await caixas.AbertoAsync(exclusivo: true, ct) is not { } caixa) return SemCaixa;
        if (await caixas.ContaCaixaAsync(ct) is not { } conta) return Erro.Regra("sem_conta_caixa", "Não há meio de pagamento em dinheiro ativo.");
        if (c.Tipo == TipoMovimentoCaixa.SANGRIA)
        {
            var resumo = await caixas.ObterAsync(caixa.Id, ct);
            if (c.Valor > resumo!.DinheiroEsperado)
                return Erro.Regra("saldo_insuficiente", $"O caixa tem R$ {resumo.DinheiroEsperado:N2} em dinheiro.");
        }
        var titulo = Titulo.DeCaixa(c.Tipo, c.Valor, c.Descricao.Trim(), relogio.Hoje, conta.MeioDinheiroId, caixa.ContaCorrenteId, caixa.Id);
        var tituloId = await titulos.InserirAsync(titulo, ct);
        await caixas.RegistrarMovimentoAsync(caixa.Id, c.Tipo, c.Valor, c.Descricao.Trim(), tituloId, ct);
        return Nada.Valor;
    }

    /// <summary>RF_F21.</summary>
    public async Task<Resultado<CaixaDto>> Handle(FecharCaixa c, CancellationToken ct)
    {
        if (await caixas.AbertoAsync(exclusivo: true, ct) is not { } caixa) return SemCaixa;
        var resumo = await caixas.ObterAsync(caixa.Id, ct);
        await caixas.FecharAsync(caixa.Id, c.ValorInformado, resumo!.DinheiroEsperado, ct);
        return (await caixas.ObterAsync(caixa.Id, ct))!;
    }

    public async Task<Resultado<Nada>> Handle(ConciliarCaixa c, CancellationToken ct) =>
        await caixas.ConciliarAsync(c.Id, ct) ? Nada.Valor : Erro.Regra("caixa_nao_fechado", "Só um caixa fechado pode ser conferido.");
}
