namespace CashFood.Domain.Cozinha;

/// <summary>Popularidade × margem, a matriz de Kasavana e Smith (1982).</summary>
public enum ClasseCardapio { ESTRELA, POPULAR, OPORTUNIDADE, REVER }

public sealed record DesempenhoProduto(string Categoria, decimal Quantidade, decimal Faturamento, decimal Custo)
{
    public decimal MargemUnitaria => Quantidade > 0 ? (Faturamento - Custo) / Quantidade : 0;
}

public static class EngenhariaCardapio
{
    /// <summary>Vende bem quem alcança 70% da fatia que teria se todos vendessem igual.</summary>
    public const decimal FatorPopularidade = 0.7m;

    /// <summary>
    /// Compara cada produto só com os da mesma categoria: refrigerante e prato têm margens de ordens diferentes.
    /// Rende bem quem tem margem por unidade igual ou maior que a média da categoria, ponderada pela quantidade.
    /// </summary>
    public static IReadOnlyList<ClasseCardapio> Classificar(IReadOnlyList<DesempenhoProduto> produtos)
    {
        var categorias = produtos.GroupBy(p => p.Categoria).ToDictionary(g => g.Key, g =>
        {
            var quantidade = g.Sum(p => p.Quantidade);
            return (Corte: FatorPopularidade * quantidade / g.Count(), Margem: quantidade > 0 ? g.Sum(p => p.Faturamento - p.Custo) / quantidade : 0);
        });
        return [.. produtos.Select(p =>
        {
            var (corte, margem) = categorias[p.Categoria];
            return (p.Quantidade >= corte, p.MargemUnitaria >= margem) switch
            {
                (true, true) => ClasseCardapio.ESTRELA,
                (true, false) => ClasseCardapio.POPULAR,
                (false, true) => ClasseCardapio.OPORTUNIDADE,
                _ => ClasseCardapio.REVER
            };
        })];
    }
}
