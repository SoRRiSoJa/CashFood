namespace CashFood.Domain.Comum;

/// <summary>CPF e CNPJ. O CNPJ aceita o formato alfanumérico vigente desde julho de 2026.</summary>
public static class Documento
{
    public static string? Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var limpo = new string([.. texto.Where(char.IsAsciiLetterOrDigit)]).ToUpperInvariant();
        return limpo.Length == 0 ? null : limpo;
    }

    public static string? SoDigitos(string? texto)
    {
        if (texto is null) return null;
        var limpo = new string([.. texto.Where(char.IsAsciiDigit)]);
        return limpo.Length == 0 ? null : limpo;
    }

    public static bool Valido(string? documento) => Normalizar(documento) switch
    {
        { Length: 11 } cpf => CpfValido(cpf),
        { Length: 14 } cnpj => CnpjValido(cnpj),
        _ => false
    };

    public static bool CpfValido(string cpf)
    {
        if (cpf.Length != 11 || !cpf.All(char.IsAsciiDigit) || cpf.Distinct().Count() == 1) return false;
        return Digito(cpf[..9], 11) == cpf[9] - '0' && Digito(cpf[..10], 11) == cpf[10] - '0';
    }

    public static bool CnpjValido(string cnpj)
    {
        if (cnpj.Length != 14 || !cnpj.All(char.IsAsciiLetterOrDigit) || cnpj.Distinct().Count() == 1) return false;
        if (!char.IsAsciiDigit(cnpj[12]) || !char.IsAsciiDigit(cnpj[13])) return false;
        return Digito(cnpj[..12], 9) == cnpj[12] - '0' && Digito(cnpj[..13], 9) == cnpj[13] - '0';
    }

    /// <summary>Chave de acesso da NF-e: 44 posições, com dígito verificador módulo 11.</summary>
    public static bool ChaveNfeValida(string? chave) =>
        chave is { Length: 44 } && chave.All(char.IsAsciiLetterOrDigit) && char.IsAsciiDigit(chave[43])
        && Digito(chave[..43], 9) == chave[43] - '0';

    /// <summary>Matriz e filiais têm as mesmas oito primeiras posições.</summary>
    public static bool MesmaEmpresa(string? a, string? b) => a is { Length: 14 } && b is { Length: 14 } && a[..8] == b[..8];

    // Módulo 11 com pesos de 2 até pesoMaximo, da direita para a esquerda. Letras valem ASCII - 48.
    private static int Digito(string corpo, int pesoMaximo)
    {
        int soma = 0, peso = 2;
        for (var i = corpo.Length - 1; i >= 0; i--)
        {
            soma += (corpo[i] - '0') * peso;
            peso = peso == pesoMaximo ? 2 : peso + 1;
        }
        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }
}
