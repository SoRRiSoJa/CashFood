using CashFood.Application.Cadastros;
using CashFood.Application.Estoque;
using CashFood.Application.Financeiro;
using CashFood.Application.Produtos;
using CashFood.Domain.Financeiro;
using CashFood.Domain.Notas;

namespace CashFood.Application.Notas;

public sealed class NotaResumo
{
    public long Id { get; init; }
    public string Origem { get; init; } = "";
    public string NumeroNota { get; init; } = "";
    public string Serie { get; init; } = "";
    public string Fornecedor { get; init; } = "";
    public DateOnly DataNota { get; init; }
    public DateOnly DataRecebimento { get; init; }
    public decimal ValorTotalNota { get; init; }
    public int Itens { get; init; }
}

public sealed class NotaCabecalho
{
    public long Id { get; init; }
    public string Origem { get; init; } = "";
    public string? ChaveAcesso { get; init; }
    public string NumeroNota { get; init; } = "";
    public string Serie { get; init; } = "";
    public long FornecedorId { get; init; }
    public string Fornecedor { get; init; } = "";
    public DateOnly? DataPedido { get; init; }
    public DateOnly DataNota { get; init; }
    public DateOnly DataRecebimento { get; init; }
    public decimal BaseCalculoIcms { get; init; }
    public decimal ValorIcms { get; init; }
    public decimal BaseIcmsSubst { get; init; }
    public decimal ValorIcmsSubst { get; init; }
    public decimal ValorTotalIpi { get; init; }
    public decimal OutrasDespesas { get; init; }
    public decimal Desconto { get; init; }
    public decimal ValorTotalProdutos { get; init; }
    public decimal ValorTotalNota { get; init; }
    public string? Observacao { get; init; }
}

public sealed class NotaItemDto
{
    public int NumeroItem { get; init; }
    public long ProdutoId { get; init; }
    public string Produto { get; init; } = "";
    public string? DescricaoFornecedor { get; init; }
    public string UnidadeCompra { get; init; } = "";
    public UnidadeMedida UnidadeEstoque { get; init; }
    public decimal QuantidadeCompra { get; init; }
    public decimal QuantidadeRecebida { get; init; }
    public decimal QtdeEmbalagem { get; init; }
    public decimal PrecoCompra { get; init; }
    public decimal ValorTotal { get; init; }
    public decimal CustoUnitario { get; init; }
}

public sealed record NotaDto(NotaCabecalho Nota, IReadOnlyList<NotaItemDto> Itens, IReadOnlyList<TituloDto> Titulos);

public sealed class ImportacaoResumo
{
    public Guid Id { get; init; }
    public string ChaveAcesso { get; init; } = "";
    public string Emitente { get; init; } = "";
    public string NumeroNota { get; init; } = "";
    public decimal ValorTotal { get; init; }
    public string Status { get; init; } = "";
    public long? NotaFiscalId { get; init; }
    public DateTime RecebidoEm { get; init; }
}

public sealed class VinculoProduto
{
    public string CodigoFornecedor { get; init; } = "";
    public string UnidadeCompra { get; init; } = "";
    public long ProdutoId { get; init; }
    public decimal QtdeEmbalagem { get; init; }
}

public sealed record NotaCompleta(NotaCabecalho Nota, IReadOnlyList<ItemNota> Itens);

public interface INotaRepository
{
    Task<Pagina<NotaResumo>> ListarAsync(string? busca, DateOnly? de, DateOnly? ate, Paginacao pagina, CancellationToken ct);
    Task<NotaDto?> ObterAsync(long id, CancellationToken ct);
    Task<bool> ExisteAsync(long fornecedorId, string serie, string numero, CancellationToken ct);
    Task<long> InserirAsync(NotaCompleta nota, CancellationToken ct);

    Task<ImportacaoResumo?> ImportacaoPorChaveAsync(string chave, CancellationToken ct);
    Task<Guid> GuardarXmlAsync(NfeDocumento nfe, string xml, CancellationToken ct);
    /// <summary>XML da importação pendente; com <paramref name="travar"/>, bloqueia confirmação simultânea.</summary>
    Task<(string Xml, string Status)?> LerXmlAsync(Guid id, bool travar, CancellationToken ct);
    Task<IReadOnlyList<ImportacaoResumo>> PendentesAsync(CancellationToken ct);
    Task MarcarProcessadaAsync(Guid id, long notaId, CancellationToken ct);
    Task<bool> DescartarAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<VinculoProduto>> VinculosAsync(long fornecedorId, CancellationToken ct);
    Task SalvarVinculoAsync(long fornecedorId, VinculoProduto vinculo, CancellationToken ct);
    /// <summary>Produtos com saldo próprio cujo GTIN está na lista.</summary>
    Task<IReadOnlyDictionary<string, long>> ProdutosPorGtinAsync(IReadOnlyCollection<string> gtins, CancellationToken ct);
}

// ---------------------------------------------------------------- recebimento

/// <summary>Parte comum entre a nota digitada (RF_F8) e a importada do XML (RF_F30).</summary>
public sealed class RecebimentoServico(INotaRepository notas, EstoqueServico estoque, ITituloRepository titulos)
{
    public async Task<Resultado<long>> RegistrarAsync(NotaCompleta completa, long? meioPagamentoId, IReadOnlyList<ParcelaNota> parcelas, CancellationToken ct)
    {
        var nota = completa.Nota;
        foreach (var item in completa.Itens)
            if (item.Validar() is { } erro) return erro;
        if (await notas.ExisteAsync(nota.FornecedorId, nota.Serie, nota.NumeroNota, ct))
            return Erro.Conflito("nota_ja_recebida", $"A nota {nota.NumeroNota}, série {nota.Serie}, deste fornecedor já foi recebida.");

        MeioPagamento? meio = null;
        if (parcelas.Count > 0)
        {
            if (meioPagamentoId is not { } meioId || (meio = await titulos.MeioAsync(meioId, ct)) is null)
                return Erro.Regra("meio_invalido", "Selecione a forma de pagamento da nota.");
        }

        var id = await notas.InserirAsync(completa, ct);
        var entradas = completa.Itens.Where(i => i.QuantidadeEstoque > 0)
            .Select(i => new Entrada(i.ProdutoId, Math.Round(i.QuantidadeEstoque, 4), i.CustoUnitario)).ToList();
        var entrada = await estoque.DarEntradaAsync(entradas, OrigemMovimento.COMPRA, ct, notaFiscalId: id);
        if (!entrada.Sucesso) return entrada.Erro!;

        // RF_F28: gera as contas a pagar.
        foreach (var (parcela, i) in parcelas.Select((p, i) => (p, i)))
        {
            var titulo = Titulo.Lancar(TipoTitulo.PAGAR, nota.Fornecedor, $"NF {nota.NumeroNota}", null, nota.DataNota, parcela.Vencimento,
                parcela.Valor, 0, 0, meio!, id, i + 1, parcelas.Count);
            if (!titulo.Sucesso) return titulo.Erro!;
            await titulos.InserirAsync(titulo.Valor, ct);
        }
        return id;
    }
}

// ---------------------------------------------------------------- nota digitada

public sealed record ItemNotaEntrada(long ProdutoId, string UnidadeCompra, decimal QuantidadeCompra, decimal QuantidadeRecebida, decimal QtdeEmbalagem,
    decimal PrecoCompra, decimal ValorIpi, decimal ValorIcmsSubst, decimal OutrasDespesas, decimal Desconto);

public sealed record ReceberNota(long FornecedorId, string NumeroNota, string Serie, DateOnly? DataPedido, DateOnly DataNota, DateOnly DataRecebimento,
    decimal BaseCalculoIcms, decimal ValorIcms, decimal BaseIcmsSubst, string? Observacao, long MeioPagamentoId, IReadOnlyList<DateOnly> Vencimentos,
    IReadOnlyList<ItemNotaEntrada> Itens, Guid? ChaveIdempotencia = null) : ICommand<long>, IIdempotente;

public sealed class ReceberNotaValidator : AbstractValidator<ReceberNota>
{
    public ReceberNotaValidator(IRelogio relogio)
    {
        RuleFor(c => c.FornecedorId).GreaterThan(0).WithMessage("Selecione o fornecedor.");
        RuleFor(c => c.NumeroNota).NotEmpty().MaximumLength(15);
        RuleFor(c => c.Serie).NotEmpty().MaximumLength(5);
        RuleFor(c => c.DataNota).NotEmpty().Must(d => d <= relogio.Hoje).WithMessage("A data da nota não pode ser futura.");
        RuleFor(c => c.DataRecebimento).NotEmpty().Must(d => d <= relogio.Hoje).WithMessage("A data de recebimento não pode ser futura.");
        RuleFor(c => c.DataPedido).Must(d => d <= relogio.Hoje).When(c => c.DataPedido is not null).WithMessage("A data do pedido não pode ser futura.");
        RuleFor(c => c.BaseCalculoIcms).GreaterThanOrEqualTo(0);
        RuleFor(c => c.ValorIcms).GreaterThanOrEqualTo(0);
        RuleFor(c => c.BaseIcmsSubst).GreaterThanOrEqualTo(0);
        RuleFor(c => c.MeioPagamentoId).GreaterThan(0).WithMessage("Selecione a forma de pagamento.");
        RuleFor(c => c.Vencimentos).NotEmpty().WithMessage("Informe ao menos um vencimento.");
        RuleFor(c => c.Itens).NotEmpty().WithMessage("Adicione ao menos um produto à nota.");
        RuleForEach(c => c.Itens).ChildRules(i =>
        {
            i.RuleFor(x => x.ProdutoId).GreaterThan(0).WithMessage("Selecione o produto do item.");
            i.RuleFor(x => x.UnidadeCompra).NotEmpty().MaximumLength(10);
        });
    }
}

// ---------------------------------------------------------------- NF-e XML

public sealed record ReceberXml(string Xml) : ICommand<Guid>
{
    public override string ToString() => $"ReceberXml {{ {Xml?.Length ?? 0} caracteres }}";
}

public sealed record DescartarImportacao(Guid Id) : ICommand<Nada>;
public sealed record ListarImportacoesPendentes : IQuery<IReadOnlyList<ImportacaoResumo>>;
public sealed record ObterPreviaImportacao(Guid Id) : IQuery<PreviaImportacao>;

public enum FormaVinculo { NENHUM, HISTORICO, GTIN }

public sealed record PreviaItem(NfeItem Item, long? ProdutoId, decimal QtdeEmbalagem, FormaVinculo Vinculo);

public sealed record PreviaImportacao(Guid Id, NfeDocumento Nota, long? FornecedorId, IReadOnlyList<PreviaItem> Itens, IReadOnlyList<string> Avisos);

/// <summary>Produto criado durante a importação, com descrição, GTIN e NCM vindos do XML quando não informados.</summary>
public sealed record NovoProduto(string? Descricao, TipoProduto Tipo, UnidadeMedida Unidade, long GrupoId);

public sealed record VinculoItem(int NumeroItem, long? ProdutoId, NovoProduto? NovoProduto, decimal QtdeEmbalagem, decimal QuantidadeRecebida);

/// <summary>Só o vínculo, a conversão e o recebido vêm do cliente. Valores fiscais são relidos do XML guardado.</summary>
public sealed record ConfirmarImportacao(Guid Id, DateOnly DataRecebimento, long? MeioPagamentoId, IReadOnlyList<ParcelaNota> Parcelas,
    string? Observacao, IReadOnlyList<VinculoItem> Itens) : ICommand<long>;

public sealed class ReceberXmlValidator : AbstractValidator<ReceberXml>
{
    public const int TamanhoMaximo = 2_000_000;
    public ReceberXmlValidator() => RuleFor(c => c.Xml).NotEmpty().WithMessage("O arquivo está vazio.")
        .MaximumLength(TamanhoMaximo).WithMessage("O arquivo passa de 2 MB.");
}

public sealed class ConfirmarImportacaoValidator : AbstractValidator<ConfirmarImportacao>
{
    public ConfirmarImportacaoValidator(IRelogio relogio)
    {
        RuleFor(c => c.DataRecebimento).NotEmpty().Must(d => d <= relogio.Hoje).WithMessage("A data de recebimento não pode ser futura.");
        RuleFor(c => c.Parcelas).NotNull();
        RuleFor(c => c.Itens).NotEmpty();
        RuleForEach(c => c.Itens).ChildRules(i =>
        {
            i.RuleFor(x => x).Must(x => x.ProdutoId is > 0 || x.NovoProduto is not null).WithName("Produto")
                .WithMessage(x => $"Item {x.NumeroItem}: vincule a um produto ou crie um novo.");
            i.RuleFor(x => x.QtdeEmbalagem).GreaterThan(0).WithMessage(x => $"Item {x.NumeroItem}: informe a conversão para o estoque.");
            i.When(x => x.NovoProduto is not null, () =>
            {
                i.RuleFor(x => x.NovoProduto!.GrupoId).GreaterThan(0).WithMessage(x => $"Item {x.NumeroItem}: selecione o grupo do novo produto.");
                i.RuleFor(x => x.NovoProduto!.Tipo).Must(t => t is TipoProduto.INSUMO or TipoProduto.MERCADORIA)
                    .WithMessage("Produtos comprados são insumo ou mercadoria.");
            });
        });
    }
}

public sealed record ListarNotas(string? Busca, DateOnly? De, DateOnly? Ate, Paginacao Pagina) : IQuery<Pagina<NotaResumo>>;
public sealed record ObterNota(long Id) : IQuery<NotaDto>;

public sealed class NotaHandlers(INotaRepository notas, RecebimentoServico recebimento, IPessoaRepository pessoas) :
    IRequestHandler<ReceberNota, Resultado<long>>,
    IRequestHandler<ListarNotas, Resultado<Pagina<NotaResumo>>>,
    IRequestHandler<ObterNota, Resultado<NotaDto>>
{
    public async Task<Resultado<long>> Handle(ReceberNota c, CancellationToken ct)
    {
        var fornecedor = await pessoas.ObterParceiroAsync(Papel.FORNECEDOR, c.FornecedorId, ct);
        if (fornecedor is null) return Erro.NaoEncontrado("Fornecedor");

        var itens = c.Itens.Select((i, n) => new ItemNota(n + 1, i.ProdutoId, null, null, i.UnidadeCompra, i.QuantidadeCompra, i.QuantidadeRecebida,
            i.QtdeEmbalagem, i.PrecoCompra, i.ValorIpi, i.ValorIcmsSubst, i.OutrasDespesas, i.Desconto)).ToList();
        var total = itens.Sum(i => i.ValorTotal);
        if (total <= 0) return Erro.Regra("valor_invalido", "O valor total da nota deve ser maior que zero.");

        var cabecalho = new NotaCabecalho
        {
            Origem = "MANUAL", NumeroNota = c.NumeroNota.Trim(), Serie = c.Serie.Trim(), FornecedorId = c.FornecedorId, Fornecedor = fornecedor.Pessoa.Nome,
            DataPedido = c.DataPedido, DataNota = c.DataNota, DataRecebimento = c.DataRecebimento, BaseCalculoIcms = c.BaseCalculoIcms,
            ValorIcms = c.ValorIcms, BaseIcmsSubst = c.BaseIcmsSubst, ValorIcmsSubst = itens.Sum(i => i.ValorIcmsSubst),
            ValorTotalIpi = itens.Sum(i => i.ValorIpi), OutrasDespesas = itens.Sum(i => i.OutrasDespesas), Desconto = itens.Sum(i => i.Desconto),
            ValorTotalProdutos = itens.Sum(i => i.ValorProdutos), ValorTotalNota = total, Observacao = c.Observacao
        };
        var valores = Domain.Vendas.Dinheiro.Parcelar(total, c.Vencimentos.Count);
        var parcelas = c.Vencimentos.Order().Select((v, i) => new ParcelaNota(v, valores[i])).ToList();
        return await recebimento.RegistrarAsync(new NotaCompleta(cabecalho, itens), c.MeioPagamentoId, parcelas, ct);
    }

    public async Task<Resultado<Pagina<NotaResumo>>> Handle(ListarNotas q, CancellationToken ct) => await notas.ListarAsync(q.Busca, q.De, q.Ate, q.Pagina, ct);

    public async Task<Resultado<NotaDto>> Handle(ObterNota q, CancellationToken ct) => await notas.ObterAsync(q.Id, ct) is { } n ? n : Erro.NaoEncontrado("Nota fiscal");
}

/// <summary>RF_F30: recebe o XML, mostra a prévia e confirma a entrada.</summary>
public sealed class ImportacaoNfeHandlers(INotaRepository notas, INfeLeitor leitor, IPessoaRepository pessoas, IProdutoRepository produtos,
    ICadastroRepository cadastros, ISefazRepository sefaz, RecebimentoServico recebimento, IMediator mediator) :
    IRequestHandler<ReceberXml, Resultado<Guid>>,
    IRequestHandler<DescartarImportacao, Resultado<Nada>>,
    IRequestHandler<ListarImportacoesPendentes, Resultado<IReadOnlyList<ImportacaoResumo>>>,
    IRequestHandler<ObterPreviaImportacao, Resultado<PreviaImportacao>>,
    IRequestHandler<ConfirmarImportacao, Resultado<long>>
{
    public async Task<Resultado<Guid>> Handle(ReceberXml c, CancellationToken ct)
    {
        var nfe = leitor.Ler(c.Xml);
        if (!nfe.Sucesso) return nfe.Erro!;
        if (await notas.ImportacaoPorChaveAsync(nfe.Valor.Chave, ct) is { } existente)
        {
            return existente.Status == "PROCESSADA"
                ? Erro.Conflito("nota_ja_recebida", $"A nota {existente.NumeroNota} de {existente.Emitente} já foi recebida.")
                : existente.Id;
        }
        return await notas.GuardarXmlAsync(nfe.Valor, c.Xml, ct);
    }

    public async Task<Resultado<Nada>> Handle(DescartarImportacao c, CancellationToken ct) =>
        await notas.DescartarAsync(c.Id, ct) ? Nada.Valor : Erro.NaoEncontrado("Importação pendente");

    public async Task<Resultado<IReadOnlyList<ImportacaoResumo>>> Handle(ListarImportacoesPendentes q, CancellationToken ct) =>
        Resultado.De(await notas.PendentesAsync(ct));

    public async Task<Resultado<PreviaImportacao>> Handle(ObterPreviaImportacao q, CancellationToken ct)
    {
        var lida = await LerPendenteAsync(q.Id, travar: false, ct);
        if (!lida.Sucesso) return lida.Erro!;
        var nfe = lida.Valor;

        var fornecedorId = await FornecedorAsync(nfe.Emitente.Documento, ct);
        var vinculos = fornecedorId is { } f ? await notas.VinculosAsync(f, ct) : [];
        var porGtin = await notas.ProdutosPorGtinAsync([.. nfe.Itens.Select(i => i.Gtin).OfType<string>().Distinct()], ct);

        var itens = new List<PreviaItem>();
        foreach (var item in nfe.Itens)
        {
            var vinculo = vinculos.FirstOrDefault(v => v.CodigoFornecedor == item.Codigo && v.UnidadeCompra == item.UnidadeCompra);
            if (vinculo is not null)
                itens.Add(new PreviaItem(item, vinculo.ProdutoId, vinculo.QtdeEmbalagem, FormaVinculo.HISTORICO));
            else if (item.Gtin is not null && porGtin.TryGetValue(item.Gtin, out var produtoId) && await produtos.BuscarAsync(produtoId, ct) is { } produto)
                itens.Add(new PreviaItem(item, produtoId, SugerirConversao(item, produto.UnidadeMedida), FormaVinculo.GTIN));
            else
                itens.Add(new PreviaItem(item, null, SugerirConversao(item, null), FormaVinculo.NENHUM));
        }
        return new PreviaImportacao(q.Id, nfe, fornecedorId, itens, await AvisosAsync(nfe, ct));
    }

    public async Task<Resultado<long>> Handle(ConfirmarImportacao c, CancellationToken ct)
    {
        var lida = await LerPendenteAsync(c.Id, travar: true, ct);
        if (!lida.Sucesso) return lida.Erro!;
        var nfe = lida.Valor;
        if (await sefaz.CanceladaAsync(nfe.Chave, ct)) return Erro.Regra("nfe_cancelada", "O fornecedor cancelou esta nota. Descarte a importação.");

        var vinculos = c.Itens.GroupBy(i => i.NumeroItem).ToDictionary(g => g.Key, g => g.First());
        if (vinculos.Count != c.Itens.Count || !vinculos.Keys.ToHashSet().SetEquals(nfe.Itens.Select(i => i.Numero)))
            return Erro.Regra("itens_divergentes", "Os itens informados não correspondem aos itens da nota.");
        if (ValidarParcelas(nfe, c.Parcelas) is { } erroParcelas) return erroParcelas;

        var fornecedor = await ObterOuCriarFornecedorAsync(nfe.Emitente, ct);
        if (!fornecedor.Sucesso) return fornecedor.Erro!;

        var itens = new List<ItemNota>();
        foreach (var item in nfe.Itens)
        {
            var vinculo = vinculos[item.Numero];
            var produtoId = await ResolverProdutoAsync(item, vinculo, ct);
            if (!produtoId.Sucesso) return produtoId.Erro!;
            itens.Add(new ItemNota(item.Numero, produtoId.Valor, item.Codigo, item.Descricao, item.UnidadeCompra, item.Quantidade, vinculo.QuantidadeRecebida,
                vinculo.QtdeEmbalagem, item.PrecoUnitario, item.ValorIpi, item.ValorIcmsSt, item.OutrasDespesas, item.Desconto) { ValorProdutos = item.ValorProdutos });
            await notas.SalvarVinculoAsync(fornecedor.Valor, new VinculoProduto
            {
                CodigoFornecedor = item.Codigo, UnidadeCompra = item.UnidadeCompra, ProdutoId = produtoId.Valor, QtdeEmbalagem = vinculo.QtdeEmbalagem
            }, ct);
        }

        var cabecalho = new NotaCabecalho
        {
            Origem = "XML", ChaveAcesso = nfe.Chave, NumeroNota = nfe.Numero, Serie = nfe.Serie, FornecedorId = fornecedor.Valor, Fornecedor = nfe.Emitente.RazaoSocial,
            DataNota = nfe.DataEmissao, DataRecebimento = c.DataRecebimento, BaseCalculoIcms = nfe.BaseIcms, ValorIcms = nfe.ValorIcms,
            BaseIcmsSubst = nfe.BaseIcmsSt, ValorIcmsSubst = nfe.ValorIcmsSt, ValorTotalIpi = nfe.ValorIpi, OutrasDespesas = nfe.OutrasDespesas,
            Desconto = nfe.Desconto, ValorTotalProdutos = nfe.ValorProdutos, ValorTotalNota = nfe.ValorNota, Observacao = c.Observacao
        };
        var nota = await recebimento.RegistrarAsync(new NotaCompleta(cabecalho, itens), c.MeioPagamentoId, c.Parcelas, ct);
        if (nota.Sucesso) await notas.MarcarProcessadaAsync(c.Id, nota.Valor, ct);
        return nota;
    }

    private async Task<Resultado<NfeDocumento>> LerPendenteAsync(Guid id, bool travar, CancellationToken ct)
    {
        if (await notas.LerXmlAsync(id, travar, ct) is not { } guardado) return Erro.NaoEncontrado("Importação");
        return guardado.Status == "PROCESSADA" ? Erro.Conflito("nota_ja_recebida", "Esta nota já foi recebida.") : leitor.Ler(guardado.Xml);
    }

    private async Task<long?> FornecedorAsync(string documento, CancellationToken ct) =>
        await pessoas.IdPorDocumentoAsync(documento, ct) is { } id && await pessoas.TemPapelAsync(Papel.FORNECEDOR, id, ct) ? id : null;

    private async Task<Resultado<long>> ObterOuCriarFornecedorAsync(NfeEmitente e, CancellationToken ct)
    {
        if (await FornecedorAsync(e.Documento, ct) is { } id) return id;
        // O documento já existe com outro papel (cliente, funcionário): acrescenta o papel sem sobrescrever os dados.
        var pessoaId = await pessoas.IdPorDocumentoAsync(e.Documento, ct) ?? await pessoas.SalvarPessoaAsync(null, new PessoaDados
        {
            Nome = e.RazaoSocial, NomeFantasia = e.NomeFantasia, Documento = e.Documento, InscricaoEstadual = e.InscricaoEstadual, Endereco = e.Endereco,
            Numero = e.Numero, Complemento = e.Complemento, Bairro = e.Bairro, Cep = e.Cep, CidadeId = e.CidadeId,
            Telefones = e.Telefone is { Length: 10 or 11 } t ? [new TelefoneDto { Ddd = t[..2], Numero = t[2..] }] : []
        }, ct);
        await pessoas.SalvarParceiroAsync(Papel.FORNECEDOR, pessoaId, "Cadastrado pela importação de NF-e", ct);
        return pessoaId;
    }

    private async Task<Resultado<long>> ResolverProdutoAsync(NfeItem item, VinculoItem vinculo, CancellationToken ct)
    {
        if (vinculo.ProdutoId is { } id)
        {
            var produto = await produtos.BuscarAsync(id, ct);
            if (produto is null) return Erro.NaoEncontrado($"Produto do item {item.Numero}");
            return produto.ControlaEstoque ? id : Erro.Regra("produto_sem_estoque", $"Item {item.Numero}: {produto.Descricao} não tem estoque próprio.");
        }
        var novo = vinculo.NovoProduto!;
        // O mesmo item pode aparecer em duas linhas da nota: a segunda reaproveita o produto criado pela primeira.
        var descricao = string.IsNullOrWhiteSpace(novo.Descricao) ? item.Descricao : novo.Descricao.Trim();
        return await mediator.Send(new CriarProdutoDaNota(new ProdutoDados
        {
            Descricao = descricao[..Math.Min(descricao.Length, 150)], Tipo = novo.Tipo, UnidadeMedida = novo.Unidade, GrupoId = novo.GrupoId,
            QtdeEmbalagem = vinculo.QtdeEmbalagem, Gtin = item.Gtin, Ncm = item.Ncm is { Length: 8 } ? item.Ncm : null,
            Tributacao = new TributacaoDto { Cest = item.Cest is { Length: 7 } ? item.Cest : null }
        }), ct);
    }

    private static Erro? ValidarParcelas(NfeDocumento nfe, IReadOnlyList<ParcelaNota> parcelas)
    {
        if (parcelas.Count == 0)
            return nfe.SemPagamento || nfe.ValorNota == 0 ? null : Erro.Regra("sem_parcelas", "Informe os vencimentos da conta a pagar.");
        var soma = parcelas.Sum(p => p.Valor);
        return soma == nfe.ValorNota || (nfe.Duplicatas.Count > 0 && soma == nfe.Duplicatas.Sum(d => d.Valor))
            ? null
            : Erro.Regra("parcelas_divergentes", $"A soma das parcelas (R$ {soma:N2}) difere do valor da nota (R$ {nfe.ValorNota:N2}).");
    }

    /// <summary>Quantas unidades de estoque há em uma unidade de compra, a partir das unidades comercial e tributável.</summary>
    internal static decimal SugerirConversao(NfeItem item, UnidadeMedida? estoque)
    {
        if (Converter(item.UnidadeCompra, 1) is { } direta) return direta;
        if (item.Quantidade > 0 && item.QuantidadeTributavel > 0 && Converter(item.UnidadeTributavel, item.QuantidadeTributavel / item.Quantidade) is { } tributavel)
            return tributavel;
        return 1;

        decimal? Converter(string? unidade, decimal quantidade)
        {
            if (Unidades.DaNfe(unidade) is not { } de) return null;
            var resultado = Unidades.Converter(quantidade, de, estoque ?? de);
            return resultado.Sucesso ? Math.Round(resultado.Valor, 4) : null;
        }
    }

    private async Task<IReadOnlyList<string>> AvisosAsync(NfeDocumento nfe, CancellationToken ct)
    {
        var avisos = new List<string>();
        if (await sefaz.CanceladaAsync(nfe.Chave, ct)) avisos.Add("O fornecedor cancelou esta nota na SEFAZ. Ela não pode ser lançada.");
        if (!nfe.Autorizada) avisos.Add("O arquivo não traz o protocolo de autorização da SEFAZ. Confira a nota no portal antes de receber.");
        var parametros = await cadastros.ParametrosAsync(ct);
        if (parametros.Cnpj is { } cnpj && nfe.DestinatarioDocumento is { } destino && cnpj != destino)
            avisos.Add("O destinatário da nota não é o CNPJ deste estabelecimento.");
        var somaItens = nfe.Itens.Sum(i => i.ValorProdutos + i.ValorIpi + i.ValorIcmsSt + i.OutrasDespesas - i.Desconto);
        if (Math.Abs(somaItens - nfe.ValorNota) > 0.05m)
            avisos.Add($"A soma dos itens (R$ {somaItens:N2}) difere do total da nota (R$ {nfe.ValorNota:N2}). O estoque usa o valor dos itens.");
        if (nfe.SemPagamento) avisos.Add("A nota foi emitida sem pagamento (bonificação ou remessa). Nenhuma conta a pagar é necessária.");
        return avisos;
    }
}

/// <summary>Uso interno da importação: não abre transação própria e reaproveita produto idêntico.</summary>
public sealed record CriarProdutoDaNota(ProdutoDados Dados) : IRequest<Resultado<long>>;

public sealed class CriarProdutoDaNotaValidator : AbstractValidator<CriarProdutoDaNota>
{
    public CriarProdutoDaNotaValidator() => RuleFor(c => c.Dados).SetValidator(new ProdutoDadosValidator());
}

public sealed class CriarProdutoDaNotaHandler(IProdutoRepository produtos) : IRequestHandler<CriarProdutoDaNota, Resultado<long>>
{
    public async Task<Resultado<long>> Handle(CriarProdutoDaNota c, CancellationToken ct)
    {
        var iguais = await produtos.ListarAsync(new FiltroProduto(c.Dados.Descricao, [c.Dados.Tipo]), new Paginacao(), ct);
        var igual = iguais.Itens.FirstOrDefault(p => p.Descricao.Equals(c.Dados.Descricao, StringComparison.OrdinalIgnoreCase) && p.UnidadeMedida == c.Dados.UnidadeMedida);
        return igual?.Id ?? await produtos.SalvarAsync(c.Dados, ct);
    }
}
