using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using CashFood.Application.Notas;
using CashFood.Infrastructure.Seguranca;
using Microsoft.Extensions.Options;

namespace CashFood.Infrastructure.Notas;

/// <summary>
/// Certificado A1. O PFX e a senha são guardados com AES-256-GCM, com chave derivada do segredo da aplicação (Jwt__Chave):
/// uma cópia do banco, sozinha, não permite usar o certificado. Se o segredo mudar, o certificado precisa ser enviado de novo.
/// </summary>
public sealed class CertificadoServico(IOptions<JwtOpcoes> opcoes) : ICertificadoServico
{
    private const string OidCnpj = "2.16.76.1.3.3", OidNomeAlternativo = "2.5.29.17";
    private readonly byte[] _chave = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(opcoes.Value.Chave), 32, info: "cashfood/certificado-digital/v1"u8.ToArray());

    private sealed record Conteudo(byte[] Pfx, string Senha);

    public Resultado<DadosCertificado> Ler(byte[] pfx, string senha)
    {
        try
        {
            using var c = X509CertificateLoader.LoadPkcs12(pfx, senha);
            if (!c.HasPrivateKey || c.GetRSAPublicKey() is null) return Erro.Regra("certificado_invalido", "O arquivo não traz a chave privada. Exporte o certificado A1 completo, em PFX ou P12.");
            if (Cnpj(c) is not { } cnpj) return Erro.Regra("certificado_invalido", "Este certificado não é de empresa (e-CNPJ).");
            var titular = c.GetNameInfo(X509NameType.SimpleName, false).Split(':')[0];
            return new DadosCertificado(titular[..Math.Min(titular.Length, 200)], cnpj, new DateTimeOffset(c.NotAfter.ToUniversalTime()));
        }
        catch (CryptographicException)
        {
            return Erro.Regra("certificado_invalido", "Não foi possível abrir o certificado. Confira a senha e se o arquivo é um A1, em PFX ou P12.");
        }
    }

    public byte[] Cifrar(byte[] pfx, string senha)
    {
        var claro = JsonSerializer.SerializeToUtf8Bytes(new Conteudo(pfx, senha));
        var saida = new byte[12 + 16 + claro.Length];
        RandomNumberGenerator.Fill(saida.AsSpan(0, 12));
        using var aes = new AesGcm(_chave, 16);
        aes.Encrypt(saida.AsSpan(0, 12), claro, saida.AsSpan(28), saida.AsSpan(12, 16));
        CryptographicOperations.ZeroMemory(claro);
        return saida;
    }

    /// <summary>Nulo quando o segredo da aplicação mudou depois do envio.</summary>
    public X509Certificate2? Abrir(byte[] cifrado)
    {
        var claro = new byte[cifrado.Length - 28];
        try
        {
            using var aes = new AesGcm(_chave, 16);
            aes.Decrypt(cifrado.AsSpan(0, 12), cifrado.AsSpan(28), cifrado.AsSpan(12, 16), claro);
            var c = JsonSerializer.Deserialize<Conteudo>(claro)!;
            return X509CertificateLoader.LoadPkcs12(c.Pfx, c.Senha);
        }
        catch (CryptographicException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(claro);
        }
    }

    // A ICP-Brasil grava o CNPJ no nome alternativo (OID 2.16.76.1.3.3) e o repete no nome comum: "EMPRESA LTDA:12345678000195".
    private static string? Cnpj(X509Certificate2 c)
    {
        if (c.Extensions[OidNomeAlternativo] is { } extensao)
        {
            var nomes = new AsnReader(extensao.RawData, AsnEncodingRules.BER).ReadSequence();
            while (nomes.HasData)
            {
                if (!nomes.PeekTag().HasSameClassAndValue(new Asn1Tag(TagClass.ContextSpecific, 0))) { nomes.ReadEncodedValue(); continue; }
                var outro = nomes.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0, true));
                if (outro.ReadObjectIdentifier() != OidCnpj) continue;
                var valor = outro.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0, true)).ReadEncodedValue();
                AsnDecoder.ReadEncodedValue(valor.Span, AsnEncodingRules.BER, out var posicao, out var tamanho, out _);
                if (Valido(Encoding.ASCII.GetString(valor.Span.Slice(posicao, tamanho))) is { } cnpj) return cnpj;
            }
        }
        return Valido(c.GetNameInfo(X509NameType.SimpleName, false).Split(':')[^1]);

        static string? Valido(string texto) => Documento.Normalizar(texto) is { Length: 14 } d && Documento.CnpjValido(d) ? d : null;
    }
}
