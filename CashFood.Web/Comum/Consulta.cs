using System.Globalization;

namespace CashFood.Web.Comum;

public static class Consulta
{
    /// <summary>Monta a query string ignorando filtros vazios.</summary>
    public static string Montar(string recurso, params (string Nome, object? Valor)[] filtros)
    {
        var partes = filtros.Select(f => (f.Nome, Valor: f.Valor switch
        {
            null or "" or false => null,
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            bool => "true",
            IFormattable x => x.ToString(null, CultureInfo.InvariantCulture),
            var x => x.ToString()
        })).Where(f => f.Valor is not null).Select(f => $"{f.Nome}={Uri.EscapeDataString(f.Valor!)}");
        return $"{recurso}?{string.Join('&', partes)}";
    }
}
