namespace CashFood.Domain.Comum;

public enum UnidadeMedida { KG, G, MG, L, ML, CM, UN }

public static class Unidades
{
    private enum Grandeza { Massa, Volume, Comprimento, Contagem }

    private static (Grandeza Grandeza, decimal Fator) Info(UnidadeMedida u) => u switch
    {
        UnidadeMedida.KG => (Grandeza.Massa, 1_000_000m),
        UnidadeMedida.G => (Grandeza.Massa, 1_000m),
        UnidadeMedida.MG => (Grandeza.Massa, 1m),
        UnidadeMedida.L => (Grandeza.Volume, 1_000m),
        UnidadeMedida.ML => (Grandeza.Volume, 1m),
        UnidadeMedida.CM => (Grandeza.Comprimento, 1m),
        UnidadeMedida.UN => (Grandeza.Contagem, 1m),
        _ => throw new ArgumentOutOfRangeException(nameof(u))
    };

    public static bool Compativeis(UnidadeMedida a, UnidadeMedida b) => Info(a).Grandeza == Info(b).Grandeza;

    public static Resultado<decimal> Converter(decimal quantidade, UnidadeMedida de, UnidadeMedida para)
    {
        var (origem, destino) = (Info(de), Info(para));
        return origem.Grandeza == destino.Grandeza
            ? quantidade * origem.Fator / destino.Fator
            : Erro.Regra("unidade_incompativel", $"Não é possível converter {de} em {para}.");
    }

    /// <summary>Interpreta a unidade comercial livre da NF-e (uCom/uTrib). Nulo quando é embalagem (CX, PCT, FD...).</summary>
    public static UnidadeMedida? DaNfe(string? texto) => texto?.Trim().TrimEnd('.').ToUpperInvariant() switch
    {
        "KG" or "KILO" or "QUILO" or "KGS" => UnidadeMedida.KG,
        "G" or "GR" or "GRAMA" => UnidadeMedida.G,
        "L" or "LT" or "LITRO" or "LTS" => UnidadeMedida.L,
        "ML" => UnidadeMedida.ML,
        "UN" or "UND" or "UNID" or "UNIDADE" or "UNI" or "PC" or "PÇ" => UnidadeMedida.UN,
        _ => null
    };
}
