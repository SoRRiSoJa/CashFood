using CashFood.Domain.Comum;

namespace CashFood.Domain.Notas;

/// <summary>Item de nota de entrada. Valores monetários são os da linha inteira.</summary>
public sealed record ItemNota(
    int NumeroItem, long ProdutoId, string? CodigoFornecedor, string? DescricaoFornecedor, string UnidadeCompra,
    decimal QuantidadeCompra, decimal QuantidadeRecebida, decimal QtdeEmbalagem, decimal PrecoCompra,
    decimal ValorIpi, decimal ValorIcmsSubst, decimal OutrasDespesas, decimal Desconto)
{
    public decimal ValorProdutos { get; init; } = Math.Round(QuantidadeCompra * PrecoCompra, 2, MidpointRounding.AwayFromZero);

    /// <summary>Custo efetivo da linha: impostos não recuperáveis e despesas entram, desconto sai.</summary>
    public decimal ValorTotal => ValorProdutos + ValorIpi + ValorIcmsSubst + OutrasDespesas - Desconto;

    public decimal QuantidadeEstoque => QuantidadeRecebida * QtdeEmbalagem;

    /// <summary>Por unidade de estoque, sobre o que foi faturado (o preço não muda se faltou mercadoria).</summary>
    public decimal CustoUnitario => Math.Round(ValorTotal / (QuantidadeCompra * QtdeEmbalagem), 6);

    public Erro? Validar()
    {
        if (QuantidadeCompra <= 0 || QtdeEmbalagem <= 0) return Invalido("quantidades devem ser maiores que zero");
        if (QuantidadeRecebida < 0 || QuantidadeRecebida > QuantidadeCompra) return Invalido("a quantidade recebida deve ficar entre zero e a comprada");
        if (PrecoCompra < 0 || ValorIpi < 0 || ValorIcmsSubst < 0 || OutrasDespesas < 0 || Desconto < 0) return Invalido("valores não podem ser negativos");
        return ValorTotal < 0 ? Invalido("o desconto é maior que o valor") : null;
    }

    private Erro Invalido(string motivo) => Erro.Regra("item_invalido", $"Item {NumeroItem}: {motivo}.");
}
