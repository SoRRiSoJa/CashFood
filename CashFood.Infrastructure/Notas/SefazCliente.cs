using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using CashFood.Application.Notas;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Refit;

namespace CashFood.Infrastructure.Notas;

public sealed class SefazOpcoes
{
    public const string Secao = "Sefaz";
    public AmbienteSefaz Ambiente { get; set; } = AmbienteSefaz.PRODUCAO;
    /// <summary>Consulta a fila de hora em hora quando há certificado. Desligado, só pelo botão.</summary>
    public bool Automatico { get; set; } = true;
    [Range(0, 20)] public int SegundosAposCiencia { get; set; } = 3;
}

/// <summary>Envio HTTP com autenticação pelo certificado. Separado para que os testes simulem a SEFAZ.</summary>
public interface ISefazTransporte
{
    Task<string> EnviarAsync(Uri endereco, string acao, string envelope, X509Certificate2 certificado, CancellationToken ct);
}

/// <summary>Web services da SEFAZ. O envelope SOAP vai pronto: a assinatura digital não admite que o XML seja serializado de novo.</summary>
public interface ISefazApi
{
    [Post("/{**caminho}")] Task<HttpResponseMessage> EnviarAsync(string caminho, [Body] HttpContent envelope, CancellationToken ct);
}

public sealed class SefazTransporte : ISefazTransporte
{
    public async Task<string> EnviarAsync(Uri endereco, string acao, string envelope, X509Certificate2 certificado, CancellationToken ct)
    {
        // O certificado é enviado pela tela e pode mudar a qualquer momento; por isso o cliente é criado a cada consulta, no máximo uma por hora.
        using var manipulador = new HttpClientHandler { ClientCertificateOptions = ClientCertificateOption.Manual, AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All };
        manipulador.ClientCertificates.Add(certificado);
        using var http = new HttpClient(manipulador) { BaseAddress = new Uri(endereco.GetLeftPart(UriPartial.Authority)), Timeout = TimeSpan.FromSeconds(20) };
        var sefaz = RestService.ForGenerated<ISefazApi>(http, new RefitSettings { TransportExceptionFactory = (_, e, _) => e });
        using var corpo = new StringContent(envelope, Encoding.UTF8);
        corpo.Headers.ContentType = new("application/soap+xml") { CharSet = "utf-8", Parameters = { new("action", $"\"{acao}\"") } };
        using var resposta = await sefaz.EnviarAsync(endereco.AbsolutePath.TrimStart('/'), corpo, ct);
        // Rejeição de negócio vem com 200; falha SOAP, com 500 e corpo XML.
        if (!resposta.IsSuccessStatusCode && resposta.StatusCode != HttpStatusCode.InternalServerError) resposta.EnsureSuccessStatusCode();
        // O Refit devolve a resposta assim que os cabeçalhos chegam; o prazo do corpo é contado aqui.
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazo.CancelAfter(http.Timeout);
        return await resposta.Content.ReadAsStringAsync(prazo.Token);
    }
}

/// <summary>
/// Web services do Ambiente Nacional: NFeDistribuicaoDFe (NT 2014.002) e NFeRecepcaoEvento4, para a manifestação do destinatário.
/// </summary>
public sealed class SefazCliente(ISefazTransporte transporte, ICertificadoServico certificados, IRelogio relogio, IOptions<SefazOpcoes> opcoes, ILogger<SefazCliente> log) : ISefazCliente
{
    private const string Portal = "http://www.portalfiscal.inf.br/nfe";
    private static readonly XNamespace Ns = Portal;
    private static readonly XmlReaderSettings Seguro = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
    private const int TamanhoMaximoDocumento = 10_000_000;

    private static readonly Dictionary<AmbienteSefaz, (Uri Distribuicao, Uri Evento)> Enderecos = new()
    {
        [AmbienteSefaz.PRODUCAO] = (new("https://www1.nfe.fazenda.gov.br/NFeDistribuicaoDFe/NFeDistribuicaoDFe.asmx"), new("https://www.nfe.fazenda.gov.br/NFeRecepcaoEvento4/NFeRecepcaoEvento4.asmx")),
        [AmbienteSefaz.HOMOLOGACAO] = (new("https://hom.nfe.fazenda.gov.br/NFeDistribuicaoDFe/NFeDistribuicaoDFe.asmx"), new("https://hom.nfe.fazenda.gov.br/NFeRecepcaoEvento4/NFeRecepcaoEvento4.asmx"))
    };

    public AmbienteSefaz Ambiente => opcoes.Value.Ambiente;
    public TimeSpan EsperaAposCiencia => TimeSpan.FromSeconds(opcoes.Value.SegundosAposCiencia);
    private string TpAmb => Ambiente == AmbienteSefaz.PRODUCAO ? "1" : "2";

    public Task<Resultado<RespostaSefaz>> ConsultarFilaAsync(InteressadoSefaz quem, long ultNsu, CancellationToken ct) =>
        DistribuirAsync(quem, new XElement(Ns + "distNSU", new XElement(Ns + "ultNSU", ultNsu.ToString("D15", CultureInfo.InvariantCulture))), ct);

    public Task<Resultado<RespostaSefaz>> ConsultarChaveAsync(InteressadoSefaz quem, string chave, CancellationToken ct) =>
        DistribuirAsync(quem, new XElement(Ns + "consChNFe", new XElement(Ns + "chNFe", chave)), ct);

    private async Task<Resultado<RespostaSefaz>> DistribuirAsync(InteressadoSefaz quem, XElement consulta, CancellationToken ct)
    {
        const string servico = $"{Portal}/wsdl/NFeDistribuicaoDFe";
        var pedido = new XElement(Ns + "distDFeInt", new XAttribute("versao", "1.01"), new XElement(Ns + "tpAmb", TpAmb),
            quem.CodigoUf is { } uf ? new XElement(Ns + "cUFAutor", uf) : null, new XElement(Ns + "CNPJ", quem.Cnpj), consulta).ToString(SaveOptions.DisableFormatting);
        var corpo = $"<nfeDistDFeInteresse xmlns=\"{servico}\"><nfeDadosMsg>{pedido}</nfeDadosMsg></nfeDistDFeInteresse>";

        var resposta = await ChamarAsync(quem, Enderecos[Ambiente].Distribuicao, $"{servico}/nfeDistDFeInteresse", _ => corpo, "retDistDFeInt", ct);
        if (!resposta.Sucesso) return resposta.Erro!;
        var r = resposta.Valor;
        return new RespostaSefaz(Inteiro(r, "cStat") ?? 999, Texto(r, "xMotivo") ?? "sem motivo informado", Longo(r, "ultNSU"), Longo(r, "maxNSU"),
            [.. r.Descendants(Ns + "docZip").Select(Abrir).OfType<DocumentoSefaz>()]);
    }

    public async Task<Resultado<Nada>> DarCienciaAsync(InteressadoSefaz quem, string chave, CancellationToken ct)
    {
        const string servico = $"{Portal}/wsdl/NFeRecepcaoEvento4";
        // Um minuto atrás: evento com hora à frente do relógio da SEFAZ é rejeitado.
        var agora = relogio.Agora.AddMinutes(-1).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        var evento = $"<evento xmlns=\"{Portal}\" versao=\"1.00\"><infEvento Id=\"ID210210{chave}01\"><cOrgao>91</cOrgao><tpAmb>{TpAmb}</tpAmb><CNPJ>{quem.Cnpj}</CNPJ><chNFe>{chave}</chNFe>"
            + $"<dhEvento>{agora}</dhEvento><tpEvento>210210</tpEvento><nSeqEvento>1</nSeqEvento><verEvento>1.00</verEvento>"
            + "<detEvento versao=\"1.00\"><descEvento>Ciencia da Operacao</descEvento></detEvento></infEvento></evento>";
        var lote = relogio.Agora.ToUnixTimeMilliseconds();

        var resposta = await ChamarAsync(quem, Enderecos[Ambiente].Evento, $"{servico}/nfeRecepcaoEvento", c =>
            $"<nfeDadosMsg xmlns=\"{servico}\"><envEvento xmlns=\"{Portal}\" versao=\"1.00\"><idLote>{lote}</idLote>{Assinar(evento, c)}</envEvento></nfeDadosMsg>", "retEnvEvento", ct);
        if (!resposta.Sucesso) return resposta.Erro!;
        var r = resposta.Valor.Element(Ns + "retEvento")?.Element(Ns + "infEvento") ?? resposta.Valor;
        // 135 e 136: registrado. 573: já havia ciência, feita por outro programa ou pelo contador.
        return Inteiro(r, "cStat") is 135 or 136 or 573 ? Nada.Valor
            : Erro.Regra($"sefaz_{Texto(r, "cStat")}", $"A SEFAZ recusou a ciência da operação ({Texto(r, "cStat")}): {Texto(r, "xMotivo")}");
    }

    private async Task<Resultado<XElement>> ChamarAsync(InteressadoSefaz quem, Uri endereco, string acao, Func<X509Certificate2, string> corpo, string esperado, CancellationToken ct)
    {
        using var certificado = ((CertificadoServico)certificados).Abrir(quem.Certificado);
        if (certificado is null) return Erro.Regra("certificado_ilegivel", "O segredo da aplicação mudou, e o certificado guardado não pode mais ser lido. Envie o certificado de novo em Ajustes.");
        try
        {
            var envelope = $"<?xml version=\"1.0\" encoding=\"utf-8\"?><soap:Envelope xmlns:soap=\"http://www.w3.org/2003/05/soap-envelope\"><soap:Body>{corpo(certificado)}</soap:Body></soap:Envelope>";
            using var leitor = XmlReader.Create(new StringReader(await transporte.EnviarAsync(endereco, acao, envelope, certificado, ct)), Seguro);
            if (XDocument.Load(leitor).Descendants(Ns + esperado).FirstOrDefault() is { } r) return r;
            log.LogWarning("A SEFAZ respondeu em {Endereco} sem o elemento {Esperado}", endereco, esperado);
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.Forbidden)
        {
            log.LogWarning(e, "A SEFAZ recusou o certificado em {Endereco}", endereco);
            return Erro.Regra("certificado_recusado", "A SEFAZ não aceitou o certificado digital. Confira se ele é da ICP-Brasil e não foi revogado.");
        }
        catch (Exception e) when (e is HttpRequestException or XmlException || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            log.LogWarning(e, "Falha na comunicação com a SEFAZ em {Endereco}", endereco);
        }
        return Erro.Regra("sefaz_indisponivel", "A SEFAZ não respondeu. Tente de novo em alguns minutos.");
    }

    // O leiaute da NF-e fixa RSA-SHA1 e C14N; outro algoritmo é rejeitado pelo schema.
    private static string Assinar(string evento, X509Certificate2 certificado)
    {
        var documento = new XmlDocument { PreserveWhitespace = true };
        documento.LoadXml(evento);
        var info = (XmlElement)documento.GetElementsByTagName("infEvento")[0]!;
        using var chave = certificado.GetRSAPrivateKey();
        var assinatura = new SignedXml(documento) { SigningKey = chave };
        assinatura.SignedInfo!.CanonicalizationMethod = SignedXml.XmlDsigC14NTransformUrl;
        assinatura.SignedInfo.SignatureMethod = SignedXml.XmlDsigRSASHA1Url;
        var referencia = new Reference($"#{info.GetAttribute("Id")}") { DigestMethod = SignedXml.XmlDsigSHA1Url };
        referencia.AddTransform(new XmlDsigEnvelopedSignatureTransform());
        referencia.AddTransform(new XmlDsigC14NTransform());
        assinatura.AddReference(referencia);
        assinatura.KeyInfo = new KeyInfo();
        assinatura.KeyInfo.AddClause(new KeyInfoX509Data(certificado));
        assinatura.ComputeSignature();
        documento.DocumentElement!.AppendChild(documento.ImportNode(assinatura.GetXml(), true));
        return documento.OuterXml;
    }

    private DocumentoSefaz? Abrir(XElement zip)
    {
        try
        {
            using var gzip = new GZipStream(new MemoryStream(Convert.FromBase64String(zip.Value)), CompressionMode.Decompress);
            using var memoria = new MemoryStream();
            var bloco = new byte[81920];
            for (int n; (n = gzip.Read(bloco)) > 0;)
            {
                memoria.Write(bloco, 0, n);
                if (memoria.Length > TamanhoMaximoDocumento) throw new InvalidDataException("Documento grande demais.");
            }
            var xml = Encoding.UTF8.GetString(memoria.GetBuffer(), 0, (int)memoria.Length).TrimStart('\uFEFF');
            using var leitor = XmlReader.Create(new StringReader(xml), Seguro);
            var raiz = XDocument.Load(leitor).Root!;
            return raiz.Name.LocalName switch
            {
                "resNFe" => new DocumentoSefaz(TipoDocumentoSefaz.RESUMO, Texto(raiz, "chNFe"), Resumo(raiz), xml),
                "nfeProc" => new DocumentoSefaz(TipoDocumentoSefaz.NOTA, null, null, xml),
                "resEvento" or "procEventoNFe" when raiz.Descendants(Ns + "tpEvento").FirstOrDefault()?.Value is "110111" or "110112" =>
                    new DocumentoSefaz(TipoDocumentoSefaz.CANCELAMENTO, raiz.Descendants(Ns + "chNFe").First().Value, null, xml),
                _ => new DocumentoSefaz(TipoDocumentoSefaz.OUTRO, null, null, xml)
            };
        }
        catch (Exception e) when (e is FormatException or InvalidDataException or XmlException or InvalidOperationException)
        {
            // Um documento ilegível não pode travar a fila inteira.
            log.LogError(e, "Documento da SEFAZ ignorado, NSU {Nsu}", (string?)zip.Attribute("NSU"));
            return null;
        }
    }

    private static ResumoNfe Resumo(XElement r)
    {
        var chave = Texto(r, "chNFe") is { Length: 44 } c ? c : throw new FormatException("Resumo sem chave de acesso.");
        var emitente = Texto(r, "xNome") ?? "Sem nome";
        return new ResumoNfe(chave, Texto(r, "CNPJ") ?? Texto(r, "CPF") ?? "", emitente[..Math.Min(emitente.Length, 150)],
            DateOnly.FromDateTime(DateTimeOffset.Parse(Texto(r, "dhEmi") ?? throw new FormatException("Resumo sem data de emissão."), CultureInfo.InvariantCulture).DateTime),
            decimal.Parse(Texto(r, "vNF") ?? "0", NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture),
            Texto(r, "cSitNFe") switch { "2" => SituacaoNfe.DENEGADA, "3" => SituacaoNfe.CANCELADA, _ => SituacaoNfe.AUTORIZADA });
    }

    private static string? Texto(XElement pai, string nome) => pai.Element(Ns + nome)?.Value.Trim() is { Length: > 0 } v ? v : null;
    private static int? Inteiro(XElement pai, string nome) => int.TryParse(Texto(pai, nome), CultureInfo.InvariantCulture, out var v) ? v : null;
    private static long? Longo(XElement pai, string nome) => long.TryParse(Texto(pai, nome), CultureInfo.InvariantCulture, out var v) ? v : null;
}

/// <summary>Consulta a fila assim que o horário permitido chega. Sem certificado, não faz nada.</summary>
public sealed class SincronizadorSefaz(IServiceScopeFactory escopos, IOptions<SefazOpcoes> opcoes, ILogger<SincronizadorSefaz> log) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!opcoes.Value.Automatico) return;
        using var relogio = new PeriodicTimer(Intervalo);
        while (await relogio.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                var repo = escopo.ServiceProvider.GetRequiredService<ISefazRepository>();
                if (await repo.CertificadoAsync(ct) is null || (await repo.SincroniaAsync(ct)).ProximaConsulta.ToUniversalTime() > DateTime.UtcNow) continue;
                var r = await escopo.ServiceProvider.GetRequiredService<SefazServico>().SincronizarAsync(ct);
                if (!r.Sucesso) log.LogWarning("Consulta à SEFAZ sem sucesso: {Motivo}", r.Erro!.Mensagem);
                else if (r.Valor > 0) log.LogInformation("{Documentos} documentos recebidos da SEFAZ", r.Valor);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogError(e, "Falha na consulta automática à SEFAZ");
            }
        }
    }
}
