using CashFood.Domain.Financeiro;

namespace CashFood.Application.Financeiro;

public sealed class TituloDto
{
    public long Id { get; init; }
    public TipoTitulo Tipo { get; init; }
    public string Favorecido { get; init; } = "";
    public string Descricao { get; init; } = "";
    public string? Observacao { get; init; }
    public DateOnly DataEmissao { get; init; }
    public DateOnly DataVencimento { get; init; }
    public DateOnly? DataPagamento { get; init; }
    public int Parcela { get; init; }
    public int TotalParcelas { get; init; }
    public decimal ValorBruto { get; init; }
    public decimal Encargos { get; init; }
    public decimal Desconto { get; init; }
    public decimal Acrescimo { get; init; }
    public decimal TaxaCartao { get; init; }
    public decimal? ValorPago { get; init; }
    public string MeioPagamento { get; init; } = "";
    public string ContaCorrente { get; init; } = "";
    public long? VendaId { get; init; }
    public long? NotaFiscalId { get; init; }
    public StatusTitulo Status { get; init; }
    public decimal ValorDevido => ValorBruto + Encargos + Acrescimo - Desconto;
}

public sealed record FiltroTitulo(TipoTitulo Tipo, StatusTitulo? Status = null, long? ContaCorrenteId = null, string? Busca = null, DateOnly? De = null, DateOnly? Ate = null);

public sealed record ListaTitulos(Pagina<TituloDto> Pagina, decimal TotalAberto, decimal TotalQuitado, decimal TotalVencido);

public interface ITituloRepository
{
    Task<MeioPagamento?> MeioAsync(long id, CancellationToken ct);
    Task<ListaTitulos> ListarAsync(FiltroTitulo filtro, Paginacao pagina, CancellationToken ct);
    Task<Titulo?> TravarAsync(long id, CancellationToken ct);
    Task<long> InserirAsync(Titulo titulo, CancellationToken ct);
    Task AtualizarAsync(Titulo titulo, CancellationToken ct);
    Task ExcluirAsync(long id, CancellationToken ct);
}

public sealed record ListarTitulos(FiltroTitulo Filtro, Paginacao Pagina) : IQuery<ListaTitulos>;

/// <summary>RF_F1 e RF_F2. Com mais de uma parcela, divide o valor em vencimentos mensais.</summary>
public sealed record LancarTitulo(TipoTitulo Tipo, long MeioPagamentoId, string Favorecido, string Descricao, string? Observacao, DateOnly DataVencimento,
    decimal ValorBruto, decimal Encargos, decimal Desconto, int Parcelas = 1, Guid? ChaveIdempotencia = null) : ICommand<int>, IIdempotente;

/// <summary>RF_F3 e RF_F4.</summary>
public sealed record QuitarTitulo(long Id, DateOnly DataPagamento, decimal ValorPago, decimal Desconto, decimal Acrescimo, string? Observacao) : ICommand<Nada>;
public sealed record CancelarTitulo(long Id) : ICommand<Nada>;
public sealed record ExcluirTitulo(long Id) : ICommand<Nada>;

public sealed class LancarTituloValidator : AbstractValidator<LancarTitulo>
{
    public LancarTituloValidator()
    {
        RuleFor(c => c.Tipo).IsInEnum();
        RuleFor(c => c.MeioPagamentoId).GreaterThan(0).WithMessage("Selecione a forma de pagamento.");
        RuleFor(c => c.Favorecido).NotEmpty().Length(2, 150);
        RuleFor(c => c.Descricao).NotEmpty().Length(3, 200);
        RuleFor(c => c.DataVencimento).NotEmpty();
        RuleFor(c => c.ValorBruto).GreaterThan(0);
        RuleFor(c => c.Encargos).GreaterThanOrEqualTo(0);
        RuleFor(c => c.Desconto).GreaterThanOrEqualTo(0).LessThan(c => c.ValorBruto).WithMessage("O desconto deve ser menor que o valor do título.");
        RuleFor(c => c.Parcelas).InclusiveBetween(1, 60);
    }
}

public sealed class QuitarTituloValidator : AbstractValidator<QuitarTitulo>
{
    public QuitarTituloValidator(IRelogio relogio)
    {
        RuleFor(c => c.DataPagamento).NotEmpty().Must(d => d <= relogio.Hoje).WithMessage("A data de pagamento não pode ser futura.");
        RuleFor(c => c.ValorPago).GreaterThan(0);
        RuleFor(c => c.Desconto).GreaterThanOrEqualTo(0);
        RuleFor(c => c.Acrescimo).GreaterThanOrEqualTo(0);
    }
}

public sealed class FinanceiroHandlers(ITituloRepository titulos, IRelogio relogio, IUsuarioAtual usuario) :
    IRequestHandler<ListarTitulos, Resultado<ListaTitulos>>,
    IRequestHandler<LancarTitulo, Resultado<int>>,
    IRequestHandler<QuitarTitulo, Resultado<Nada>>,
    IRequestHandler<CancelarTitulo, Resultado<Nada>>,
    IRequestHandler<ExcluirTitulo, Resultado<Nada>>
{
    public async Task<Resultado<ListaTitulos>> Handle(ListarTitulos q, CancellationToken ct) => await titulos.ListarAsync(q.Filtro, q.Pagina, ct);

    public async Task<Resultado<int>> Handle(LancarTitulo c, CancellationToken ct)
    {
        if (await titulos.MeioAsync(c.MeioPagamentoId, ct) is not { } meio) return Erro.NaoEncontrado("Forma de pagamento");
        var valores = Domain.Vendas.Dinheiro.Parcelar(c.ValorBruto, c.Parcelas);
        var encargos = Domain.Vendas.Dinheiro.Parcelar(c.Encargos, c.Parcelas);
        var descontos = Domain.Vendas.Dinheiro.Parcelar(c.Desconto, c.Parcelas);
        for (var i = 0; i < c.Parcelas; i++)
        {
            var titulo = Titulo.Lancar(c.Tipo, c.Favorecido.Trim(), c.Descricao.Trim(), c.Observacao, relogio.Hoje, c.DataVencimento.AddMonths(i),
                valores[i], encargos[i], descontos[i], meio, null, i + 1, c.Parcelas);
            if (!titulo.Sucesso) return titulo.Erro!;
            await titulos.InserirAsync(titulo.Valor, ct);
        }
        return c.Parcelas;
    }

    public async Task<Resultado<Nada>> Handle(QuitarTitulo c, CancellationToken ct)
    {
        if (await titulos.TravarAsync(c.Id, ct) is not { } titulo) return Erro.NaoEncontrado("Título");
        // Na ERS, o atendente quita contas a receber; contas a pagar são só do gerente.
        if (titulo.Tipo == TipoTitulo.PAGAR && usuario.Nivel == NivelAcesso.ATENDENTE)
            return new Erro("acesso_negado", "Só o gerente pode quitar contas a pagar.", TipoErro.NaoAutorizado);
        var resultado = titulo.Quitar(c.DataPagamento, c.ValorPago, c.Desconto, c.Acrescimo, c.Observacao);
        if (resultado.Sucesso) await titulos.AtualizarAsync(titulo, ct);
        return resultado;
    }

    public async Task<Resultado<Nada>> Handle(CancelarTitulo c, CancellationToken ct)
    {
        if (await titulos.TravarAsync(c.Id, ct) is not { } titulo) return Erro.NaoEncontrado("Título");
        var resultado = titulo.Cancelar();
        if (resultado.Sucesso) await titulos.AtualizarAsync(titulo, ct);
        return resultado;
    }

    public async Task<Resultado<Nada>> Handle(ExcluirTitulo c, CancellationToken ct)
    {
        if (await titulos.TravarAsync(c.Id, ct) is not { } titulo) return Erro.NaoEncontrado("Título");
        if (titulo.Status == StatusTitulo.QUITADO) return Erro.Regra("titulo_quitado", "Título quitado não pode ser excluído.");
        if (titulo.VendaId is not null || titulo.NotaFiscalId is not null)
            return Erro.Regra("titulo_vinculado", "Este título foi gerado por uma venda ou nota. Cancele em vez de excluir.");
        await titulos.ExcluirAsync(c.Id, ct);
        return Nada.Valor;
    }
}
