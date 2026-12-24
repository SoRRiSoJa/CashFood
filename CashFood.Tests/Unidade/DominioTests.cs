using Bogus;
using CashFood.Domain.Cadastros;
using CashFood.Domain.Comum;
using CashFood.Domain.Financeiro;
using CashFood.Domain.Notas;
using CashFood.Domain.Vendas;
using CashFood.Infrastructure.Notas;
using CashFood.Tests.Dados;

namespace CashFood.Tests.Unidade;

public sealed class DominioTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 24);
    private static readonly MeioPagamento Credito = new(1, "Crédito", TipoMeioPagamento.CARTAO_CREDITO, 30, 6, 3m, 1);

    [Fact]
    public void Parcelas_somam_exatamente_o_valor()
    {
        var faker = new Faker();
        for (var i = 0; i < 500; i++)
        {
            var (valor, n) = (Math.Round(faker.Random.Decimal(1, 5000), 2), faker.Random.Int(1, 24));
            var parcelas = Dinheiro.Parcelar(valor, n);
            Assert.Equal(n, parcelas.Count);
            Assert.Equal(valor, parcelas.Sum());
            Assert.True(parcelas.Max() - parcelas.Min() <= 0.01m * n);
        }
    }

    [Fact]
    public void Custo_medio_pondera_pelo_saldo()
    {
        Assert.Equal(12m, Produto.CustoMedio(10, 10, 10, 14));
        Assert.Equal(14m, Produto.CustoMedio(0, 10, 5, 14));
    }

    [Fact]
    public void Venda_no_dinheiro_nasce_quitada_e_no_credito_fica_em_aberto()
    {
        var dinheiro = Titulo.DeVenda(new MeioPagamento(1, "Dinheiro", TipoMeioPagamento.DINHEIRO, 0, 1, 0, 1), 50, 1, Hoje, "Mesa 1", "Consumo", 1, 1).Valor;
        Assert.Equal(StatusTitulo.QUITADO, Assert.Single(dinheiro).Status);

        var credito = Titulo.DeVenda(Credito, 100, 3, Hoje, "Mesa 1", "Consumo", 1, 1).Valor;
        Assert.All(credito, t => Assert.Equal(StatusTitulo.ABERTO, t.Status));
        Assert.Equal(100, credito.Sum(t => t.ValorBruto));
        Assert.Equal(3, credito.Sum(t => t.TaxaCartao));
        Assert.Equal(Hoje.AddDays(30), credito[0].DataVencimento);
    }

    [Fact]
    public void Titulo_quitado_nao_quita_de_novo_nem_cancela()
    {
        var t = Titulo.Lancar(TipoTitulo.PAGAR, "Fornecedor", "Compra", null, Hoje, Hoje, 100, 0, 0, Credito, 1).Valor;
        Assert.True(t.Quitar(Hoje, 100, 0, 0, null).Sucesso);
        Assert.False(t.Quitar(Hoje, 100, 0, 0, null).Sucesso);
        Assert.False(t.Cancelar().Sucesso);
    }

    [Fact]
    public void Custo_da_nota_inclui_impostos_e_nao_muda_com_falta_de_mercadoria()
    {
        var item = new ItemNota(1, 1, null, null, "CX", 5, 4, 12, 36, 3, 6, 20, 5);
        Assert.Equal(204, item.ValorTotal);
        Assert.Equal(48, item.QuantidadeEstoque);
        Assert.Equal(3.4m, item.CustoUnitario);
        Assert.NotNull((item with { QuantidadeRecebida = 6 }).Validar());
    }

    [Theory]
    [InlineData("529.982.247-25", true)]
    [InlineData("529.982.247-24", false)]
    [InlineData("111.111.111-11", false)]
    [InlineData("11.222.333/0001-81", true)]
    [InlineData("12.ABC.345/01DE-35", true)] // CNPJ alfanumérico, exemplo da Receita Federal
    [InlineData("12.ABC.345/01DE-36", false)]
    public void Valida_cpf_e_cnpj(string documento, bool valido) => Assert.Equal(valido, Documento.Valido(documento));

    [Fact]
    public void Le_a_nfe_com_impostos_por_item_e_duplicatas()
    {
        var (chave, xml) = NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("A1", "Refrigerante", "CX", 5, 36, Ipi: 3, St: 6, Frete: 20, Desconto: 5), new ItemExemplo("B2", "Arroz", "KG", 2.5m, 8));
        var nota = new NfeLeitor().Ler(xml).Valor;
        Assert.Equal(chave, nota.Chave);
        Assert.True(nota.Autorizada);
        Assert.Equal(224, nota.ValorNota);
        Assert.Equal((3m, 6m, 20m, 5m), (nota.Itens[0].ValorIpi, nota.Itens[0].ValorIcmsSt, nota.Itens[0].OutrasDespesas, nota.Itens[0].Desconto));
        Assert.Null(nota.Itens[0].Gtin);
        Assert.Equal(224, Assert.Single(nota.Duplicatas).Valor);
    }

    [Theory]
    [InlineData("não é xml")]
    [InlineData("<a/>")]
    [InlineData("<!DOCTYPE a [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><a>&x;</a>")]
    public void Recusa_arquivo_que_nao_e_nfe(string xml) => Assert.False(new NfeLeitor().Ler(xml).Sucesso);
}
