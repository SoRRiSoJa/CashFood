using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CashFood.Application.Financeiro;

namespace CashFood.Infrastructure.Financeiro;

/// <summary>
/// Lê OFX 1.x (SGML, com marcas sem fechamento) e 2.x (XML) com a mesma varredura de marcas.
/// Aceita os desvios comuns dos bancos brasileiros: codificação diferente da declarada, vírgula decimal,
/// linhas de saldo entre os lançamentos e lançamento sem data ou sem FITID.
/// </summary>
public sealed partial class ExtratoLeitor : IExtratoLeitor
{
    private const int MaximoLinhas = 20_000;

    [GeneratedRegex(@"<(/?)([A-Za-z0-9_.]+)[^>]*>([^<]*)", RegexOptions.CultureInvariant)]
    private static partial Regex Marca();
    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();

    public Resultado<ExtratoLido> Ler(byte[] arquivo)
    {
        var texto = Decodificar(arquivo);
        var inicio = texto.IndexOf("<OFX>", StringComparison.OrdinalIgnoreCase);
        if (inicio < 0) return Invalido("O arquivo não é um extrato OFX. No site do banco, escolha o formato OFX ou Money.");

        var geral = new Dictionary<string, string>();
        var contas = new HashSet<string>();
        var brutas = new List<Dictionary<string, string>>();
        Dictionary<string, string>? atual = null;
        foreach (Match m in Marca().Matches(texto, inicio))
        {
            var (fecha, nome, valor) = (m.Groups[1].Length > 0, m.Groups[2].Value.ToUpperInvariant(), WebUtility.HtmlDecode(m.Groups[3].Value).Trim());
            if (nome == "STMTTRN")
            {
                atual = null;
                if (!fecha) brutas.Add(atual = []);
                if (brutas.Count > MaximoLinhas) return Invalido("O extrato tem lançamentos demais. Exporte um período menor.");
            }
            else if (nome == "BANKTRANLIST") atual = null;
            else if (!fecha && valor.Length > 0)
            {
                // A conta de destino de uma transferência também usa ACCTID, mas dentro do lançamento.
                if (atual is null && nome == "ACCTID") contas.Add(valor);
                (atual ?? geral).TryAdd(nome, valor);
            }
            if (nome == "CCSTMTRS") return Invalido("Este arquivo é de fatura de cartão de crédito. A conciliação usa o extrato da conta corrente.");
        }
        if (contas.Count > 1) return Invalido("O arquivo tem extratos de mais de uma conta. Exporte uma conta por vez.");

        var fimPeriodo = Data(geral.GetValueOrDefault("DTEND"));
        var linhas = new List<ExtratoLinhaLida>();
        foreach (var b in brutas)
        {
            var valorTexto = Espacos().Replace(b.GetValueOrDefault("TRNAMT") ?? "", "");
            var descricao = Descricao(b);
            // "Saldo anterior" e "Saldo do dia" vêm como lançamento sem valor em alguns bancos.
            if (valorTexto is "" or "." or ",") continue;
            if (Valor(valorTexto) is not { } valor) return Invalido($"O lançamento \"{descricao}\" tem um valor que não pôde ser lido: {valorTexto}.");
            var fitid = b.GetValueOrDefault("FITID");
            if (valor == 0 || (fitid is null && descricao.StartsWith("SALDO", StringComparison.OrdinalIgnoreCase))) continue;
            if ((Data(b.GetValueOrDefault("DTPOSTED")) ?? fimPeriodo) is not { } data) return Invalido($"O lançamento \"{descricao}\" está sem data.");
            linhas.Add(new ExtratoLinhaLida(data, valor, descricao, fitid is { Length: > 255 } ? fitid[..255] : fitid));
        }
        if (linhas.Count == 0) return Invalido("O extrato não tem lançamentos.");

        var saldo = Valor(Espacos().Replace(geral.GetValueOrDefault("BALAMT") ?? "", ""));
        var saldoEm = Data(geral.GetValueOrDefault("DTASOF"));
        if (saldo is null || saldoEm is null) (saldo, saldoEm) = (null, null);
        return new ExtratoLido(geral.GetValueOrDefault("ACCTID"), linhas.Min(l => l.Data), linhas.Max(l => l.Data), saldo, saldoEm, linhas);
    }

    // Há bancos que declaram 1252 e gravam UTF-8. Texto acentuado em 1252 quase nunca é UTF-8 válido, então os bytes decidem.
    private static string Decodificar(byte[] arquivo)
    {
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(arquivo);
        }
        catch (DecoderFallbackException)
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetString(arquivo);
        }
    }

    private static string Descricao(Dictionary<string, string> b)
    {
        var (nome, memo) = (b.GetValueOrDefault("NAME") ?? "", b.GetValueOrDefault("MEMO") ?? "");
        var junto = nome.Length == 0 || memo.Contains(nome, StringComparison.OrdinalIgnoreCase) ? memo : memo.Length == 0 || nome.Contains(memo, StringComparison.OrdinalIgnoreCase) ? nome : $"{nome} {memo}";
        junto = Espacos().Replace(junto, " ").Trim();
        if (junto.Length == 0) junto = b.GetValueOrDefault("TRNTYPE") ?? "Sem descrição";
        return junto.Length <= 200 ? junto : junto[..200];
    }

    /// <summary>Só o dia escrito no arquivo importa: aplicar o fuso poderia mudar a data do lançamento.</summary>
    private static DateOnly? Data(string? texto) =>
        texto is { Length: >= 8 } && DateOnly.TryParseExact(texto[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>O último separador é o decimal. Mais de duas casas indicam milhar sem centavos, e adivinhar erraria por mil vezes.</summary>
    private static decimal? Valor(string texto)
    {
        var separador = texto.LastIndexOfAny(['.', ',']);
        var (inteiro, centavos) = separador < 0 ? (texto, "") : (texto[..separador].Replace(".", "").Replace(",", ""), texto[(separador + 1)..].TrimEnd('0'));
        if (centavos.Length > 2 || (separador >= 0 && texto.Length - separador - 1 == 3 && texto.IndexOfAny(['.', ',']) != separador)) return null;
        if (inteiro is "" or "-" or "+") inteiro += "0";
        return decimal.TryParse($"{inteiro}.{(centavos.Length == 0 ? "0" : centavos)}", NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) && Math.Abs(v) < 1_000_000_000_000 ? v : null;
    }

    private static Erro Invalido(string mensagem) => Erro.Regra("ofx_invalido", mensagem);
}
