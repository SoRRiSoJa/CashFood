using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CashFood.Web.Comum;

/// <summary>
/// Aceita "1.234,56" e também "12.5": sem isto, o binder pt-BR leria "12.5" como 125.
/// Um ponto que separa grupos de três dígitos ("1.500") é milhar.
/// </summary>
public sealed partial class DecimalBinder : IModelBinder
{
    [GeneratedRegex(@"^-?\d{1,3}(\.\d{3})+$")] private static partial Regex Milhar();

    public static bool Ler(string texto, out decimal valor)
    {
        texto = texto.Replace("R$", "").Replace(" ", "").Replace("\u00A0", "").Trim();
        if (texto.Contains(',') || Milhar().IsMatch(texto)) texto = texto.Replace(".", "").Replace(',', '.');
        return decimal.TryParse(texto, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out valor);
    }

    public Task BindModelAsync(ModelBindingContext contexto)
    {
        var resultado = contexto.ValueProvider.GetValue(contexto.ModelName);
        if (resultado == ValueProviderResult.None) return Task.CompletedTask;
        contexto.ModelState.SetModelValue(contexto.ModelName, resultado);
        var texto = resultado.FirstValue;
        if (string.IsNullOrWhiteSpace(texto))
        {
            // Campo decimal vazio vale zero; decimal? vazio vale nulo.
            contexto.Result = ModelBindingResult.Success(contexto.ModelMetadata.IsReferenceOrNullableType ? null : 0m);
        }
        else if (Ler(texto, out var valor)) contexto.Result = ModelBindingResult.Success(valor);
        else contexto.ModelState.TryAddModelError(contexto.ModelName, $"\"{texto}\" não é um número válido.");
        return Task.CompletedTask;
    }
}

public sealed class DecimalBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext c) => c.Metadata.UnderlyingOrModelType == typeof(decimal) ? new DecimalBinder() : null;
}
