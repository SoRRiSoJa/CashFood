using System.Text;
using CashFood.Application.Financeiro;
using CashFood.Domain.Comum;
using CashFood.Domain.Financeiro;
using CashFood.Infrastructure.Financeiro;

namespace CashFood.Tests.Unidade;

public sealed class ConciliacaoTests
{
    private static readonly DateOnly Dia = new(2026, 12, 10);

    private static string Ofx(string lancamentos, string conta = "12345-6", string saldo = "<LEDGERBAL><BALAMT>100.50<DTASOF>20261231</LEDGERBAL>") => $"""
        OFXHEADER:100
        DATA:OFXSGML
        ENCODING:USASCII
        CHARSET:1252

        <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><CURDEF>BRL<BANKACCTFROM><BANKID>001<ACCTID>{conta}<ACCTTYPE>CHECKING</BANKACCTFROM>
        <BANKTRANLIST><DTSTART>20261201<DTEND>20261231120000[-3:BRT]
        {lancamentos}
        </BANKTRANLIST>{saldo}</STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
        """;
    private static string Linha(string valor, string memo = "PIX", string? fitid = "1", string? data = "20261210") =>
        $"<STMTTRN><TRNTYPE>OTHER{(data is null ? "" : $"<DTPOSTED>{data}")}<TRNAMT>{valor}{(fitid is null ? "" : $"<FITID>{fitid}")}<MEMO>{memo}</STMTTRN>";
    private static Resultado<ExtratoLido> Ler(string texto) => new ExtratoLeitor().Ler(Encoding.UTF8.GetBytes(texto));

    [Fact]
    public void Le_sgml_sem_fechamento_e_xml_do_mesmo_jeito()
    {
        var sgml = Ler(Ofx(Linha("-55.90", "TARIFA &amp; CIA"))).Valor;
        var xml = Ler("<?xml version=\"1.0\"?><OFX><BANKACCTFROM><ACCTID>12345-6</ACCTID></BANKACCTFROM><BANKTRANLIST><DTEND>20261231</DTEND><STMTTRN><DTPOSTED>20261210000000[-3:BRT]</DTPOSTED><TRNAMT>-55.90</TRNAMT><FITID>1</FITID><MEMO>TARIFA &amp; CIA</MEMO></STMTTRN></BANKTRANLIST><LEDGERBAL><BALAMT>100.50</BALAMT><DTASOF>20261231</DTASOF></LEDGERBAL></OFX>").Valor;
        Assert.Equal(new ExtratoLinhaLida(Dia, -55.90m, "TARIFA & CIA", "1"), Assert.Single(sgml.Linhas));
        Assert.Equal(sgml.Linhas, xml.Linhas);
        Assert.Equal((sgml.Conta, sgml.Saldo, sgml.SaldoEm), (xml.Conta, xml.Saldo, xml.SaldoEm));
    }

    [Theory]
    [InlineData("1234.56", "1234.56")]
    [InlineData("-1.234,56", "-1234.56")]
    [InlineData("6000.000,00", "6000000")]
    [InlineData("+10", "10")]
    [InlineData("-.50", "-0.5")]
    [InlineData("150.0000", "150")]
    [InlineData("1,234.5", "1234.5")]
    public void Le_os_formatos_de_valor_dos_bancos(string texto, string esperado) => Assert.Equal(decimal.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture), Assert.Single(Ler(Ofx(Linha(texto))).Valor.Linhas).Valor);

    [Theory]
    [InlineData("1.234")]
    [InlineData("abc")]
    public void Valor_ambiguo_ou_ilegivel_recusa_o_arquivo(string texto) => Assert.False(Ler(Ofx(Linha(texto))).Sucesso);

    [Fact]
    public void Tolera_desvios_conhecidos_dos_bancos()
    {
        // Linha de saldo, lançamento sem data (vale o fim do período) e sem FITID, e data do saldo inválida.
        var extrato = Ler(Ofx(Linha("0.00", "SALDO ANTERIOR") + Linha("", "SALDO DO DIA") + Linha("10.00", fitid: null, data: null), saldo: "<LEDGERBAL><BALAMT>5.00<DTASOF>00000000</LEDGERBAL>")).Valor;
        var linha = Assert.Single(extrato.Linhas);
        Assert.Equal((new DateOnly(2026, 12, 31), 10m, null), (linha.Data, linha.Valor, linha.Fitid));
        Assert.Null(extrato.Saldo);
    }

    [Fact]
    public void Acentos_saem_certos_em_utf8_e_em_1252()
    {
        var texto = Ofx(Linha("10.00", "TRANSFERÊNCIA PÃO"));
        var latino = CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetBytes(texto);
        Assert.Equal("TRANSFERÊNCIA PÃO", Ler(texto).Valor.Linhas[0].Descricao);
        Assert.Equal("TRANSFERÊNCIA PÃO", new ExtratoLeitor().Ler(latino).Valor.Linhas[0].Descricao);
    }

    [Fact]
    public void Recusa_o_que_nao_e_extrato_de_uma_conta_corrente()
    {
        Assert.False(Ler("data;valor").Sucesso);
        Assert.False(Ler(Ofx("")).Sucesso);
        Assert.False(Ler(Ofx(Linha("1.00")).Replace("STMTRS", "CCSTMTRS")).Sucesso);
        Assert.False(Ler(Ofx(Linha("1.00")).Replace("</OFX>", "<ACCTID>999</OFX>")).Sucesso);
    }

    [Fact]
    public void Reimportar_nao_repete_mesmo_com_fitid_repetido_ausente_ou_trocado()
    {
        ExtratoLinhaLida L(string? fitid, string texto = "PIX") => new(Dia, 10, texto, fitid);
        ExtratoLancamento G(long id, string? fitid, string texto = "PIX") => new() { Id = id, Data = Dia, Valor = 10, Descricao = texto, Fitid = fitid };

        // Duas vendas iguais no mesmo arquivo são duas, mesmo com o mesmo FITID.
        Assert.Equal(2, ConciliacaoHandlers.SoNovas([L("A"), L("A")], []).Count);
        Assert.Empty(ConciliacaoHandlers.SoNovas([L("A"), L("A")], [G(1, "A"), G(2, "A")]));
        Assert.Single(ConciliacaoHandlers.SoNovas([L(null), L(null)], [G(1, null)]));
        // O banco trocou o FITID; depois, trocou a descrição.
        Assert.Empty(ConciliacaoHandlers.SoNovas([L("B")], [G(1, "A")]));
        Assert.Empty(ConciliacaoHandlers.SoNovas([L("A", "PIX RECEBIDO")], [G(1, "A")]));
        Assert.Single(ConciliacaoHandlers.SoNovas([L("B", "OUTRO")], [G(1, "A")]));
    }

    [Theory]
    [InlineData("12345-6", "0001 0000123456", true)]
    [InlineData("12345-6", "12345", true)]
    [InlineData("12345-6", "99999", false)]
    [InlineData(null, "99999", true)]
    public void Confere_o_numero_da_conta(string? cadastro, string arquivo, bool mesma) => Assert.Equal(mesma, ConciliacaoHandlers.MesmaConta(cadastro, arquivo));

    // ------------------------------------------------------------ sugestões
    private static CandidatoConciliacao Titulo(long id, decimal valor, int dias = 0, string favorecido = "Fornecedor", TipoTitulo tipo = TipoTitulo.PAGAR,
        long meio = 1, TipoMeioPagamento tipoMeio = TipoMeioPagamento.PIX, int emissao = -30, bool aberto = true) =>
        new(id, tipo, meio, tipoMeio, Dia.AddDays(dias), valor, favorecido, aberto, Dia.AddDays(emissao));
    private static CandidatoConciliacao Cartao(long id, decimal valor, int dias, long meio = 5) => Titulo(id, valor, dias, "Mesa", TipoTitulo.RECEBER, meio, TipoMeioPagamento.CARTAO_CREDITO);
    private static IReadOnlyDictionary<long, IReadOnlyList<long>> Sugerir(LinhaExtrato[] linhas, params CandidatoConciliacao[] titulos) => Conciliador.Sugerir(linhas, titulos);

    [Fact]
    public void Sugere_o_mesmo_valor_na_data_mais_proxima_sem_repetir_titulo()
    {
        var s = Sugerir([new(1, Dia, -100, "PAG"), new(2, Dia.AddDays(5), -100, "PAG"), new(3, Dia, 100, "PIX"), new(4, Dia, -99, "PAG")], Titulo(10, 100), Titulo(11, 100, 5));
        Assert.Equal([10], s[1]);
        Assert.Equal([11], s[2]);
        Assert.Equal(2, s.Count);
    }

    [Fact]
    public void Contas_iguais_de_fornecedores_diferentes_so_com_o_nome_no_extrato()
    {
        CandidatoConciliacao[] titulos = [Titulo(10, 100, favorecido: "Padaria São João"), Titulo(11, 100, favorecido: "Gás Rápido")];
        Assert.Empty(Sugerir([new(1, Dia, -100, "PAGAMENTO")], titulos));
        Assert.Equal([10], Sugerir([new(1, Dia, -100, "PIX PADARIA SAO JOAO")], titulos)[1]);
    }

    [Fact]
    public void Deposito_de_cartao_reune_as_vendas_do_fim_de_semana()
    {
        CandidatoConciliacao[] vendas = [Cartao(1, 30.10m, -2), Cartao(2, 20, -1), Cartao(3, 50.05m, 0), Cartao(4, 77, -7), Cartao(5, 12, 0, meio: 6)];
        Assert.Equal([1, 2, 3], Sugerir([new(9, Dia, 100.15m, "CIELO")], vendas)[9].Order());
        Assert.Equal([1, 2, 3, 5], Sugerir([new(9, Dia, 112.15m, "CIELO")], vendas)[9].Order());
        Assert.Empty(Sugerir([new(9, Dia, 110, "CIELO")], vendas));
    }

    [Fact]
    public void Nao_sugere_quitar_antes_da_emissao() => Assert.Empty(Sugerir([new(1, Dia, -100, "PAG")], Titulo(10, 100, emissao: 1)));
}
