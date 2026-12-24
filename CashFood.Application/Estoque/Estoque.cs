using CashFood.Application.Cozinha;
using CashFood.Application.Produtos;
using CashFood.Domain.Cadastros;
using CashFood.Domain.Cozinha;

namespace CashFood.Application.Estoque;

public sealed record Entrada(long ProdutoId, decimal Quantidade, decimal CustoUnitario);

/// <summary>
/// RF_F25: único ponto que altera saldo. Trava os produtos em ordem de id e grava uma linha no razão por alteração.
/// </summary>
public sealed class EstoqueServico(IProdutoRepository produtos, IOutbox outbox)
{
    /// <summary>Baixa os consumos e devolve o custo total do que saiu.</summary>
    public async Task<Resultado<decimal>> BaixarAsync(IReadOnlyList<Consumo> consumos, OrigemMovimento origem, CancellationToken ct,
        string? motivo = null, long? vendaItemId = null, long? producaoId = null)
    {
        var travados = await produtos.TravarAsync(consumos.Select(c => c.ProdutoId), ct);
        decimal custo = 0;
        foreach (var consumo in consumos)
        {
            if (!travados.TryGetValue(consumo.ProdutoId, out var produto)) return Erro.NaoEncontrado($"Produto {consumo.ProdutoId}");
            var saida = produto.DarSaida(consumo.Quantidade);
            if (!saida.Sucesso) return saida.Erro!;
            custo += consumo.Quantidade * produto.PrecoCusto;
            await GravarAsync(produto, TipoMovimentoEstoque.SAIDA, origem, consumo.Quantidade, motivo, vendaItemId, producaoId, null, ct);
        }
        return custo;
    }

    /// <summary>Devolve <paramref name="fracao"/> do que o item de venda de fato consumiu.</summary>
    public async Task<Resultado<Nada>> EstornarItemAsync(long vendaItemId, decimal fracao, string motivo, CancellationToken ct)
    {
        var consumos = await produtos.ConsumoDoItemAsync(vendaItemId, ct);
        var travados = await produtos.TravarAsync(consumos.Select(c => c.ProdutoId), ct);
        foreach (var consumo in consumos)
        {
            var quantidade = fracao == 1 ? consumo.Quantidade : Math.Round(consumo.Quantidade * fracao, 4);
            if (quantidade <= 0) continue;
            var produto = travados[consumo.ProdutoId];
            var devolucao = produto.Devolver(quantidade);
            if (!devolucao.Sucesso) return devolucao;
            await GravarAsync(produto, TipoMovimentoEstoque.ENTRADA, OrigemMovimento.ESTORNO, quantidade, motivo, vendaItemId, null, null, ct);
        }
        return Nada.Valor;
    }

    /// <summary>Entrada por compra ou produção: atualiza o custo médio e avisa as fichas que dependem dele.</summary>
    public async Task<Resultado<Nada>> DarEntradaAsync(IReadOnlyList<Entrada> entradas, OrigemMovimento origem, CancellationToken ct,
        long? producaoId = null, long? notaFiscalId = null)
    {
        var travados = await produtos.TravarAsync(entradas.Select(e => e.ProdutoId), ct);
        var custosAntes = travados.ToDictionary(p => p.Key, p => p.Value.PrecoCusto);
        foreach (var entrada in entradas)
        {
            if (!travados.TryGetValue(entrada.ProdutoId, out var produto)) return Erro.NaoEncontrado($"Produto {entrada.ProdutoId}");
            var resultado = produto.DarEntrada(entrada.Quantidade, entrada.CustoUnitario);
            if (!resultado.Sucesso) return resultado;
            await GravarAsync(produto, TipoMovimentoEstoque.ENTRADA, origem, entrada.Quantidade, null, null, producaoId, notaFiscalId, ct, entrada.CustoUnitario);
        }
        foreach (var (id, produto) in travados)
            if (produto.PrecoCusto != custosAntes[id]) await outbox.PublicarAsync(new CustoProdutoAlterado(id), ct);
        return Nada.Valor;
    }

    /// <summary>RF_F26: leva o saldo ao valor contado.</summary>
    public async Task<Resultado<Nada>> AjustarAsync(long produtoId, decimal novoSaldo, string motivo, CancellationToken ct)
    {
        var travados = await produtos.TravarAsync([produtoId], ct);
        if (!travados.TryGetValue(produtoId, out var produto)) return Erro.NaoEncontrado("Produto");
        var diferenca = novoSaldo - produto.EstoqueAtual;
        if (diferenca == 0) return Erro.Regra("sem_diferenca", "O saldo informado é igual ao atual.");
        var resultado = diferenca > 0 ? produto.Devolver(diferenca) : produto.DarSaida(-diferenca);
        if (!resultado.Sucesso) return resultado;
        await GravarAsync(produto, diferenca > 0 ? TipoMovimentoEstoque.ENTRADA : TipoMovimentoEstoque.SAIDA, OrigemMovimento.AJUSTE,
            Math.Abs(diferenca), motivo, null, null, null, ct);
        return Nada.Valor;
    }

    private async Task GravarAsync(Produto produto, TipoMovimentoEstoque tipo, OrigemMovimento origem, decimal quantidade, string? motivo,
        long? vendaItemId, long? producaoId, long? notaFiscalId, CancellationToken ct, decimal? custo = null)
    {
        await produtos.GravarSaldoAsync(produto, ct);
        await produtos.RegistrarMovimentoAsync(new MovimentoEstoque(produto.Id, tipo, origem, quantidade, produto.EstoqueAtual,
            custo ?? produto.PrecoCusto, motivo, vendaItemId, producaoId, notaFiscalId), ct);
    }
}

public sealed record AjustarEstoque(long ProdutoId, decimal NovoSaldo, string Motivo) : ICommand<Nada>;
public sealed record ListarMovimentos(long? ProdutoId, OrigemMovimento? Origem, DateOnly? De, DateOnly? Ate, Paginacao Pagina) : IQuery<Pagina<MovimentoDto>>;

public sealed class AjustarEstoqueValidator : AbstractValidator<AjustarEstoque>
{
    public AjustarEstoqueValidator()
    {
        RuleFor(c => c.ProdutoId).GreaterThan(0).WithMessage("Selecione o produto.");
        RuleFor(c => c.NovoSaldo).GreaterThanOrEqualTo(0);
        RuleFor(c => c.Motivo).NotEmpty().Length(3, 200);
    }
}

public sealed class EstoqueHandlers(EstoqueServico estoque, IProdutoRepository produtos) :
    IRequestHandler<AjustarEstoque, Resultado<Nada>>,
    IRequestHandler<ListarMovimentos, Resultado<Pagina<MovimentoDto>>>
{
    public Task<Resultado<Nada>> Handle(AjustarEstoque c, CancellationToken ct) => estoque.AjustarAsync(c.ProdutoId, c.NovoSaldo, c.Motivo.Trim(), ct);

    public async Task<Resultado<Pagina<MovimentoDto>>> Handle(ListarMovimentos q, CancellationToken ct) =>
        await produtos.MovimentosAsync(q.ProdutoId, q.Origem, q.De, q.Ate, q.Pagina, ct);
}
