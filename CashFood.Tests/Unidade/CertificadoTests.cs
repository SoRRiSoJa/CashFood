using CashFood.Infrastructure.Notas;
using CashFood.Infrastructure.Seguranca;
using CashFood.Tests.Dados;
using Microsoft.Extensions.Options;

namespace CashFood.Tests.Unidade;

public sealed class CertificadoTests
{
    private static CertificadoServico Servico(string chave = "um-segredo-de-teste-com-mais-de-32-caracteres") => new(Options.Create(new JwtOpcoes { Chave = chave }));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Le_o_cnpj_do_nome_alternativo_ou_do_nome_comum(bool alternativo)
    {
        var cnpj = NfeExemplo.Cnpj();
        var lido = Servico().Ler(CertificadoExemplo.Pfx(cnpj, noNomeAlternativo: alternativo), CertificadoExemplo.Senha);
        Assert.Equal((cnpj, "EMPRESA DE TESTE LTDA"), (lido.Valor.Documento, lido.Valor.Titular));
    }

    [Fact]
    public void Recusa_senha_errada_arquivo_estranho_e_certificado_sem_cnpj()
    {
        Assert.False(Servico().Ler(CertificadoExemplo.Pfx(NfeExemplo.Cnpj()), "errada").Sucesso);
        Assert.False(Servico().Ler([1, 2, 3], "").Sucesso);
        Assert.False(Servico().Ler(CertificadoExemplo.Pfx(null), CertificadoExemplo.Senha).Sucesso);
    }

    [Fact]
    public void So_abre_com_o_segredo_da_aplicacao()
    {
        var cifrado = Servico().Cifrar(CertificadoExemplo.Pfx(NfeExemplo.Cnpj()), CertificadoExemplo.Senha);
        using var aberto = Servico().Abrir(cifrado);
        Assert.True(aberto!.HasPrivateKey);
        Assert.Null(Servico("outro-segredo-de-teste-com-mais-de-32-caracteres").Abrir(cifrado));
        cifrado[^1] ^= 1;
        Assert.Null(Servico().Abrir(cifrado));
    }
}
