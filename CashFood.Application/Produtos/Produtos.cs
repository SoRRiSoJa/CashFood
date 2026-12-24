using CashFood.Domain.Cadastros;

namespace CashFood.Application.Produtos;

public sealed class ProdutoResumo
{
    public long Id { get; init; }
    public string CodigoReferencia { get; init; } = "";
    public string Descricao { get; init; } = "";
    public TipoProduto Tipo { get; init; }
    public UnidadeMedida UnidadeMedida { get; init; }
    public string Grupo { get; init; } = "";
    public decimal PrecoCusto { get; init; }
    public decimal PrecoVenda { get; init; }
    public decimal EstoqueAtual { get; init; }
    public decimal EstoqueMinimo { get; init; }
    public bool TemComposicao { get; init; }
    public bool Ativo { get; init; }
}

public sealed class TributacaoDto
{
    public decimal PercentualPis { get; init; }
    public string? CstPis { get; init; }
    public string? Cfop { get; init; }
    public string? CstCofins { get; init; }
    public decimal PercentualCofins { get; init; }
    public string? Csosn { get; init; }
    public decimal AliquotaCsosn { get; init; }
    public string? Cest { get; init; }
    public decimal AliquotaIcms { get; init; }
    public decimal AliquotaFederal { get; init; }
    public decimal AliquotaEstadual { get; init; }
    public decimal AliquotaMunicipal { get; init; }
    public SituacaoTributaria SituacaoTributaria { get; init; } = SituacaoTributaria.TRIBUTADO;
}

public sealed class ProdutoDados
{
    public long? Id { get; init; }
    /// <summary>Vazio na criação gera um código sequencial.</summary>
    public string? CodigoReferencia { get; init; }
    public string Descricao { get; init; } = "";
    public string? Gtin { get; init; }
    public TipoProduto Tipo { get; init; }
    public UnidadeMedida UnidadeMedida { get; init; }
    public decimal QtdeEmbalagem { get; init; } = 1;
    public string? Ncm { get; init; }
    public decimal PrecoCusto { get; init; }
    public decimal PrecoVenda { get; init; }
    /// <summary>Na criação, é o saldo inicial. Na alteração é ignorado.</summary>
    public decimal EstoqueAtual { get; init; }
    public decimal EstoqueMinimo { get; init; }
    public long GrupoId { get; init; }
    public bool Ativo { get; init; } = true;
    public TributacaoDto Tributacao { get; set; } = new();
}

public sealed record FiltroProduto(string? Busca = null, TipoProduto[]? Tipos = null, long? GrupoId = null, bool EstoqueBaixo = false, bool IncluirInativos = false);

public sealed record MovimentoEstoque(long ProdutoId, TipoMovimentoEstoque Tipo, OrigemMovimento Origem, decimal Quantidade, decimal SaldoApos,
    decimal CustoUnitario, string? Motivo = null, long? VendaItemId = null, long? ProducaoId = null, long? NotaFiscalId = null);

public sealed class MovimentoDto
{
    public long Id { get; init; }
    public DateTime CriadoEm { get; init; }
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public UnidadeMedida Unidade { get; init; }
    public TipoMovimentoEstoque Tipo { get; init; }
    public OrigemMovimento Origem { get; init; }
    public decimal Quantidade { get; init; }
    public decimal SaldoApos { get; init; }
    public decimal CustoUnitario { get; init; }
    public string? Motivo { get; init; }
    public string Usuario { get; init; } = "";
}

public interface IProdutoRepository
{
    Task<Pagina<ProdutoResumo>> ListarAsync(FiltroProduto filtro, Paginacao pagina, CancellationToken ct);
    Task<ProdutoDados?> ObterAsync(long id, CancellationToken ct);
    Task<Produto?> BuscarAsync(long id, CancellationToken ct);
    Task<bool> CodigoEmUsoAsync(string codigo, long? excetoId, CancellationToken ct);
    /// <summary>Verdadeiro se há saldo, movimento, ficha ou venda: tipo e unidade não podem mais mudar.</summary>
    Task<bool> TemHistoricoAsync(long id, CancellationToken ct);
    Task<long> SalvarAsync(ProdutoDados dados, CancellationToken ct);

    /// <summary>Trava as linhas (FOR UPDATE) em ordem de id.</summary>
    Task<IReadOnlyDictionary<long, Produto>> TravarAsync(IEnumerable<long> ids, CancellationToken ct);
    Task GravarSaldoAsync(Produto produto, CancellationToken ct);
    Task AtualizarCustoAsync(long id, decimal custo, CancellationToken ct);
    Task RegistrarMovimentoAsync(MovimentoEstoque movimento, CancellationToken ct);
    /// <summary>Consumo líquido (saídas menos estornos) de um item de venda, por produto.</summary>
    Task<IReadOnlyList<Domain.Cozinha.Consumo>> ConsumoDoItemAsync(long vendaItemId, CancellationToken ct);
    Task<Pagina<MovimentoDto>> MovimentosAsync(long? produtoId, OrigemMovimento? origem, DateOnly? de, DateOnly? ate, Paginacao pagina, CancellationToken ct);
}

public sealed record ListarProdutos(FiltroProduto Filtro, Paginacao Pagina) : IQuery<Pagina<ProdutoResumo>>;
public sealed record ObterProduto(long Id) : IQuery<ProdutoDados>;
public sealed record SalvarProduto(ProdutoDados Dados) : ICommand<long>;

public sealed class SalvarProdutoValidator : AbstractValidator<SalvarProduto>
{
    public SalvarProdutoValidator() => RuleFor(c => c.Dados).NotNull().SetValidator(new ProdutoDadosValidator());
}

public sealed class ProdutoDadosValidator : AbstractValidator<ProdutoDados>
{
    public ProdutoDadosValidator()
    {
        RuleFor(p => p.CodigoReferencia).MaximumLength(30);
        RuleFor(p => p.Descricao).NotEmpty().Length(2, 150);
        RuleFor(p => p.Tipo).IsInEnum();
        RuleFor(p => p.UnidadeMedida).IsInEnum();
        RuleFor(p => p.Gtin).Matches("^([0-9]{8}|[0-9]{12,14})$").When(p => !string.IsNullOrEmpty(p.Gtin)).WithMessage("O GTIN deve ter 8, 12, 13 ou 14 dígitos.");
        RuleFor(p => p.Ncm).Matches("^[0-9]{8}$").When(p => !string.IsNullOrEmpty(p.Ncm)).WithMessage("O NCM deve ter 8 dígitos.");
        RuleFor(p => p.QtdeEmbalagem).GreaterThan(0);
        RuleFor(p => p.PrecoCusto).GreaterThanOrEqualTo(0);
        RuleFor(p => p.PrecoVenda).GreaterThanOrEqualTo(0);
        RuleFor(p => p.EstoqueAtual).GreaterThanOrEqualTo(0);
        RuleFor(p => p.EstoqueMinimo).GreaterThanOrEqualTo(0);
        RuleFor(p => p.GrupoId).GreaterThan(0).WithMessage("Selecione o grupo.");
        RuleFor(p => p.Tributacao).NotNull().ChildRules(t =>
        {
            t.RuleFor(x => x.Cfop).Matches("^[1-7][0-9]{3}$").When(x => !string.IsNullOrEmpty(x.Cfop)).WithMessage("O CFOP deve ter 4 dígitos.");
            t.RuleFor(x => x.Cest).Matches("^[0-9]{7}$").When(x => !string.IsNullOrEmpty(x.Cest)).WithMessage("O CEST deve ter 7 dígitos.");
            t.RuleFor(x => x.CstPis).MaximumLength(3);
            t.RuleFor(x => x.CstCofins).MaximumLength(3);
            t.RuleFor(x => x.Csosn).MaximumLength(4);
            t.RuleFor(x => x.PercentualPis).InclusiveBetween(0, 100);
            t.RuleFor(x => x.PercentualCofins).InclusiveBetween(0, 100);
            t.RuleFor(x => x.AliquotaCsosn).InclusiveBetween(0, 100);
            t.RuleFor(x => x.AliquotaIcms).InclusiveBetween(0, 100);
            t.RuleFor(x => x.AliquotaFederal).InclusiveBetween(0, 100);
            t.RuleFor(x => x.AliquotaEstadual).InclusiveBetween(0, 100);
            t.RuleFor(x => x.AliquotaMunicipal).InclusiveBetween(0, 100);
        });
    }
}

public sealed class ProdutoHandlers(IProdutoRepository produtos, Estoque.EstoqueServico estoque, IOutbox outbox) :
    IRequestHandler<ListarProdutos, Resultado<Pagina<ProdutoResumo>>>,
    IRequestHandler<ObterProduto, Resultado<ProdutoDados>>,
    IRequestHandler<SalvarProduto, Resultado<long>>
{
    public async Task<Resultado<Pagina<ProdutoResumo>>> Handle(ListarProdutos q, CancellationToken ct) => await produtos.ListarAsync(q.Filtro, q.Pagina, ct);

    public async Task<Resultado<ProdutoDados>> Handle(ObterProduto q, CancellationToken ct) =>
        await produtos.ObterAsync(q.Id, ct) is { } p ? p : Erro.NaoEncontrado("Produto");

    public async Task<Resultado<long>> Handle(SalvarProduto c, CancellationToken ct)
    {
        var dados = c.Dados;
        if (!string.IsNullOrWhiteSpace(dados.CodigoReferencia) && await produtos.CodigoEmUsoAsync(dados.CodigoReferencia, dados.Id, ct))
            return Erro.Conflito("codigo_em_uso", "Já existe um produto com este código de referência.");

        Produto? atual = null;
        if (dados.Id is { } id)
        {
            atual = await produtos.BuscarAsync(id, ct);
            if (atual is null) return Erro.NaoEncontrado("Produto");
            if ((atual.Tipo != dados.Tipo || atual.UnidadeMedida != dados.UnidadeMedida) && await produtos.TemHistoricoAsync(id, ct))
                return Erro.Regra("produto_com_historico", "Tipo e unidade não podem mudar depois que o produto tem movimento ou composição.");
        }
        var salvo = await produtos.SalvarAsync(dados, ct);
        // Na alteração o saldo enviado é ignorado: ele só muda por movimento.
        if (atual is null && dados.EstoqueAtual > 0)
        {
            var inicial = await estoque.AjustarAsync(salvo, dados.EstoqueAtual, "Saldo inicial", ct);
            if (!inicial.Sucesso) return inicial.Erro!;
        }
        if (atual is not null && atual.PrecoCusto != dados.PrecoCusto) await outbox.PublicarAsync(new Cozinha.CustoProdutoAlterado(salvo), ct);
        return salvo;
    }
}
