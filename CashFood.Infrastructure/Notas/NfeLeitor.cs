using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using CashFood.Application.Notas;

namespace CashFood.Infrastructure.Notas;

/// <summary>
/// Lê NF-e modelo 55, com ou sem o envelope nfeProc. Não valida a assinatura digital:
/// a autorização é conferida pelo protocolo presente no arquivo.
/// </summary>
public sealed class NfeLeitor : INfeLeitor
{
    private static readonly XNamespace Ns = "http://www.portalfiscal.inf.br/nfe";

    // Sem DTD nem entidades externas: o arquivo vem de fora.
    private static readonly XmlReaderSettings Seguro = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4_000_000 };

    public Resultado<NfeDocumento> Ler(string xml)
    {
        XDocument documento;
        try
        {
            using var leitor = XmlReader.Create(new StringReader(xml.TrimStart('\uFEFF', ' ', '\r', '\n', '\t')), Seguro);
            documento = XDocument.Load(leitor);
        }
        catch (XmlException)
        {
            return Invalido("O arquivo não é um XML válido.");
        }

        var raiz = documento.Root!;
        if (raiz.Name.LocalName is "procEventoNFe" or "evento" or "envEvento") return Invalido("Este arquivo é um evento da NF-e (cancelamento ou carta de correção), não a nota.");
        if (raiz.Name.LocalName is "resNFe") return Invalido("Este arquivo é só o resumo da NF-e. Baixe o XML completo.");
        var info = raiz.DescendantsAndSelf(Ns + "infNFe").FirstOrDefault();
        if (info is null) return Invalido("O arquivo não é uma NF-e.");

        try
        {
            return Montar(raiz, info);
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
            return Invalido($"A NF-e está incompleta ou com valor inválido: {e.Message}");
        }
    }

    private static Resultado<NfeDocumento> Montar(XElement raiz, XElement info)
    {
        var ide = Obrigatorio(info, "ide");
        if (Texto(ide, "mod") != "55") return Invalido("Só NF-e modelo 55 é aceita na entrada de mercadorias.");

        var chave = ((string?)info.Attribute("Id") ?? "").Replace("NFe", "", StringComparison.Ordinal);
        if (!Documento.ChaveNfeValida(chave)) return Invalido("A chave de acesso da NF-e é inválida.");

        var protocolo = raiz.Descendants(Ns + "infProt").FirstOrDefault();
        var situacao = Texto(protocolo, "cStat");
        if (protocolo is not null && situacao is not ("100" or "150")) return Invalido($"A NF-e não está autorizada (situação {situacao}).");
        if (protocolo is not null && Texto(protocolo, "chNFe") != chave) return Invalido("O protocolo de autorização pertence a outra nota.");

        var emit = Obrigatorio(info, "emit");
        var documento = Documento.Normalizar(Texto(emit, "CNPJ") ?? Texto(emit, "CPF"));
        if (!Documento.Valido(documento)) return Invalido("O CNPJ do emitente é inválido.");
        var ender = emit.Element(Ns + "enderEmit");
        var dest = info.Element(Ns + "dest");
        var total = Obrigatorio(Obrigatorio(info, "total"), "ICMSTot");

        var emissao = Texto(ide, "dhEmi") is { } dh
            ? DateOnly.FromDateTime(DateTimeOffset.Parse(dh, CultureInfo.InvariantCulture).DateTime)
            : DateOnly.ParseExact(Texto(ide, "dEmi") ?? throw new FormatException("data de emissão ausente"), "yyyy-MM-dd", CultureInfo.InvariantCulture);

        var itens = info.Elements(Ns + "det").Select(LerItem).ToList();
        if (itens.Count == 0) return Invalido("A NF-e não tem itens.");
        if (itens.Any(i => i.Quantidade <= 0)) return Invalido("A NF-e tem item sem quantidade: nota complementar ou de ajuste não dá entrada em estoque.");

        var duplicatas = info.Element(Ns + "cobr")?.Elements(Ns + "dup")
            .Where(d => Decimal(d, "vDup") > 0)
            .Select(d => new ParcelaNota(Texto(d, "dVenc") is { } v ? DateOnly.ParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture) : emissao, Decimal(d, "vDup")))
            .ToList() ?? [];
        var pagamentos = info.Element(Ns + "pag")?.Elements(Ns + "detPag").Select(p => Texto(p, "tPag")).ToList() ?? [];

        return new NfeDocumento(
            chave, Texto(ide, "nNF") ?? throw new FormatException("número da nota ausente"), Texto(ide, "serie") ?? "0", emissao,
            new NfeEmitente(documento!, Cortar(Texto(emit, "xNome"), 150) ?? documento!, Cortar(Texto(emit, "xFant"), 150), Cortar(Texto(emit, "IE"), 20),
                Cortar(Texto(ender, "xLgr"), 150), Cortar(Texto(ender, "nro"), 10), Cortar(Texto(ender, "xCpl"), 80), Cortar(Texto(ender, "xBairro"), 80),
                Texto(ender, "CEP"), int.TryParse(Texto(ender, "cMun"), out var cidade) ? cidade : null, Documento.SoDigitos(Texto(ender, "fone"))),
            Documento.Normalizar(Texto(dest, "CNPJ") ?? Texto(dest, "CPF")),
            Decimal(total, "vBC"), Decimal(total, "vICMS"), Decimal(total, "vBCST"), Decimal(total, "vST") + Decimal(total, "vFCPST"),
            Decimal(total, "vIPI") + Decimal(total, "vIPIDevol"), Decimal(total, "vFrete") + Decimal(total, "vSeg") + Decimal(total, "vOutro") + Decimal(total, "vII"),
            Decimal(total, "vDesc"), Decimal(total, "vProd"), Decimal(total, "vNF"), Texto(info.Element(Ns + "infAdic"), "infCpl"),
            protocolo is not null, pagamentos.Count > 0 && pagamentos.All(p => p == "90"), itens, duplicatas);
    }

    private static NfeItem LerItem(XElement det)
    {
        var prod = Obrigatorio(det, "prod");
        var imposto = det.Element(Ns + "imposto");
        var icms = imposto?.Element(Ns + "ICMS")?.Elements().FirstOrDefault();
        var compoeTotal = Texto(prod, "indTot") != "0";
        // ICMS desonerado só reduz o total quando o emitente indica a dedução.
        var desonerado = Texto(icms, "indDeduzDeson") == "1" ? Decimal(icms, "vICMSDeson") : 0;

        return new NfeItem(
            int.Parse((string?)det.Attribute("nItem") ?? throw new FormatException("item sem número"), CultureInfo.InvariantCulture),
            Texto(prod, "cProd") ?? "", Gtin(Texto(prod, "cEAN")) ?? Gtin(Texto(prod, "cEANTrib")), Texto(prod, "xProd") ?? "", Texto(prod, "NCM"), Texto(prod, "CEST"),
            Texto(prod, "CFOP") ?? "", Cortar(Texto(prod, "uCom"), 10) ?? "UN", Decimal(prod, "qCom"), Decimal(prod, "vUnCom"), compoeTotal ? Decimal(prod, "vProd") : 0,
            Texto(prod, "uTrib"), Decimal(prod, "qTrib"),
            Decimal(imposto?.Element(Ns + "IPI")?.Element(Ns + "IPITrib"), "vIPI") + Decimal(det.Element(Ns + "impostoDevol")?.Element(Ns + "IPI"), "vIPIDevol"),
            Decimal(icms, "vICMSST") + Decimal(icms, "vFCPST"),
            Decimal(prod, "vFrete") + Decimal(prod, "vSeg") + Decimal(prod, "vOutro") + Decimal(imposto?.Element(Ns + "II"), "vII"),
            Decimal(prod, "vDesc") + desonerado);
    }

    private static string? Gtin(string? texto) => texto is { Length: 8 or 12 or 13 or 14 } && texto.All(char.IsAsciiDigit) ? texto : null;

    private static XElement Obrigatorio(XElement pai, string nome) => pai.Element(Ns + nome) ?? throw new FormatException($"grupo {nome} ausente");

    private static string? Texto(XElement? pai, string nome) => pai?.Element(Ns + nome)?.Value.Trim() is { Length: > 0 } v ? v : null;

    private static string? Cortar(string? texto, int tamanho) => texto is null || texto.Length <= tamanho ? texto : texto[..tamanho];

    private static decimal Decimal(XElement? pai, string nome) =>
        Texto(pai, nome) is { } v ? decimal.Parse(v, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) : 0;

    private static Erro Invalido(string mensagem) => Erro.Regra("nfe_invalida", mensagem);
}
