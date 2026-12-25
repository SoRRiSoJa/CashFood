using System.Collections.Concurrent;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using CashFood.Infrastructure.Notas;

namespace CashFood.Tests.Dados;

/// <summary>Certificado de teste no formato da ICP-Brasil: CNPJ no nome alternativo e no nome comum.</summary>
public static class CertificadoExemplo
{
    public const string Senha = "senha-do-pfx";

    // Fedora e RHEL desligam assinaturas SHA-1 no OpenSSL, mas o leiaute da NF-e as exige. A imagem da API não tem essa restrição.
    [ModuleInitializer]
    internal static void PermitirSha1()
    {
        if (OperatingSystem.IsLinux()) _ = setenv("OPENSSL_ENABLE_SHA1_SIGNATURES", "1", 1);
    }

    [DllImport("libc", CharSet = CharSet.Ansi, BestFitMapping = false)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern int setenv(string nome, string valor, int substituir);

    public static byte[] Pfx(string? cnpj, DateTimeOffset? validoAte = null, bool noNomeAlternativo = true)
    {
        using var chave = RSA.Create(2048);
        var pedido = new CertificateRequest($"CN=EMPRESA DE TESTE LTDA{(cnpj is null || noNomeAlternativo ? "" : $":{cnpj}")}", chave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (cnpj is not null && noNomeAlternativo)
        {
            var asn = new System.Formats.Asn1.AsnWriter(System.Formats.Asn1.AsnEncodingRules.DER);
            var contexto0 = new System.Formats.Asn1.Asn1Tag(System.Formats.Asn1.TagClass.ContextSpecific, 0, true);
            using (asn.PushSequence())
            using (asn.PushSequence(contexto0))
            {
                asn.WriteObjectIdentifier("2.16.76.1.3.3");
                using (asn.PushSequence(contexto0)) asn.WriteOctetString(Encoding.ASCII.GetBytes(cnpj));
            }
            pedido.CertificateExtensions.Add(new X509Extension("2.5.29.17", asn.Encode(), false));
        }
        var fim = validoAte ?? DateTimeOffset.UtcNow.AddYears(1);
        using var certificado = pedido.CreateSelfSigned(fim.AddYears(-1).AddDays(-1), fim);
        return certificado.Export(X509ContentType.Pfx, Senha);
    }
}

/// <summary>Ambiente Nacional simulado: fila por NSU em lotes de 50, consulta por chave e ciência com assinatura conferida.</summary>
public sealed class SefazFalsa : ISefazTransporte
{
    private const string Portal = "http://www.portalfiscal.inf.br/nfe";
    private static readonly XNamespace Ns = Portal;

    private sealed record Nota(string Resumo, string Xml) { public bool Ciencia { get; set; } }
    private readonly List<(long Nsu, string Xml)> _fila = [];
    private readonly ConcurrentDictionary<string, Nota> _notas = new();
    private long _nsu;

    public List<XElement> Pedidos { get; } = [];
    public bool ForaDoAr { get; set; }
    public bool ConsumoIndevido { get; set; }

    public string Emitir(string xml, string chave, decimal valor, string emitente, bool naFila = true)
    {
        var resumo = $"""<resNFe xmlns="{Portal}" versao="1.01"><chNFe>{chave}</chNFe><CNPJ>{chave[6..20]}</CNPJ><xNome>{emitente}</xNome><IE>1</IE><dhEmi>{DateTime.UtcNow:yyyy-MM-dd}T10:00:00-03:00</dhEmi><tpNF>1</tpNF><vNF>{valor.ToString(System.Globalization.CultureInfo.InvariantCulture)}</vNF><cSitNFe>1</cSitNFe></resNFe>""";
        _notas[chave] = new Nota(resumo, xml);
        if (naFila) _fila.Add((++_nsu, resumo));
        return chave;
    }

    public void Cancelar(string chave) => _fila.Add((++_nsu, $"""<resEvento xmlns="{Portal}" versao="1.01"><chNFe>{chave}</chNFe><tpEvento>110111</tpEvento></resEvento>"""));

    public Task<string> EnviarAsync(Uri endereco, string acao, string envelope, X509Certificate2 certificado, CancellationToken ct)
    {
        if (ForaDoAr) throw new HttpRequestException("sem rede");
        Assert.True(certificado.HasPrivateKey);
        var pedido = XDocument.Parse(envelope, LoadOptions.PreserveWhitespace);
        Pedidos.Add(pedido.Root!);
        var corpo = pedido.Descendants(Ns + "infEvento").Any() ? Evento(envelope) : Distribuir(pedido);
        return Task.FromResult($"""<?xml version="1.0"?><soap:Envelope xmlns:soap="http://www.w3.org/2003/05/soap-envelope"><soap:Body>{corpo}</soap:Body></soap:Envelope>""");
    }

    private string Distribuir(XDocument pedido)
    {
        string Resposta(int situacao, string motivo, long ult, params (long Nsu, string Xml)[] documentos) =>
            $"<r><retDistDFeInt xmlns=\"{Portal}\" versao=\"1.01\"><cStat>{situacao}</cStat><xMotivo>{motivo}</xMotivo><ultNSU>{ult:D15}</ultNSU><maxNSU>{_nsu:D15}</maxNSU>"
            + (documentos.Length == 0 ? "" : $"<loteDistDFeInt>{string.Concat(documentos.Select(d => $"<docZip NSU=\"{d.Nsu:D15}\" schema=\"x\">{Zip(d.Xml)}</docZip>"))}</loteDistDFeInt>") + "</retDistDFeInt></r>";

        if (ConsumoIndevido) return Resposta(656, "Rejeicao: Consumo Indevido", _nsu);
        if (pedido.Descendants(Ns + "ultNSU").FirstOrDefault() is { } ult)
        {
            Assert.Equal(15, ult.Value.Length);
            var lote = _fila.Where(d => d.Nsu > long.Parse(ult.Value)).Take(50).ToArray();
            return lote.Length == 0 ? Resposta(137, "Nenhum documento localizado", _nsu) : Resposta(138, "Documento(s) localizado(s)", lote[^1].Nsu, lote);
        }
        return _notas.TryGetValue(pedido.Descendants(Ns + "chNFe").Single().Value, out var nota)
            ? Resposta(138, "Documento localizado", 0, (0, nota.Ciencia ? nota.Xml : nota.Resumo)) : Resposta(217, "Rejeicao: NF-e inexistente", 0);
    }

    private string Evento(string envelope)
    {
        var xml = new XmlDocument { PreserveWhitespace = true };
        xml.LoadXml(envelope);
        // A SEFAZ confere cada evento separado do envelope.
        var evento = new XmlDocument { PreserveWhitespace = true };
        evento.LoadXml(((XmlElement)xml.GetElementsByTagName("evento")[0]!).OuterXml);
        var assinatura = new SignedXml(evento);
        assinatura.LoadXml((XmlElement)evento.GetElementsByTagName("Signature")[0]!);
        var conferido = assinatura.CheckSignatureReturningKey(out _) && assinatura.SignatureMethod == SignedXml.XmlDsigRSASHA1Url;
        var chave = evento.GetElementsByTagName("chNFe")[0]!.InnerText;
        var (situacao, motivo) = !conferido ? (297, "Rejeicao: Assinatura difere do calculado") : _notas[chave].Ciencia ? (573, "Rejeicao: Duplicidade de Evento") : (135, "Evento registrado e vinculado a NF-e");
        if (conferido) _notas[chave].Ciencia = true;
        return $"""<r><retEnvEvento xmlns="{Portal}" versao="1.00"><cStat>128</cStat><xMotivo>Lote processado</xMotivo><retEvento versao="1.00"><infEvento><cStat>{situacao}</cStat><xMotivo>{motivo}</xMotivo></infEvento></retEvento></retEnvEvento></r>""";
    }

    private static string Zip(string xml)
    {
        using var saida = new MemoryStream();
        using (var gzip = new GZipStream(saida, CompressionLevel.Fastest)) gzip.Write(Encoding.UTF8.GetBytes(xml));
        return Convert.ToBase64String(saida.ToArray());
    }
}
