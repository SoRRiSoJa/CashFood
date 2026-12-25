using CashFood.Application.Relatorios;
using CashFood.Domain.Cozinha;

namespace CashFood.Tests.Unidade;

public sealed class PainelTests
{
    [Fact]
    public void Cardapio_cruza_popularidade_e_margem()
    {
        // Média ponderada da margem: (100×5 + 90×20 + 10×30 + 10×2) ÷ 210 = 12,48. Corte de popularidade: 70% de 210 ÷ 4 = 36,75.
        var classes = EngenhariaCardapio.Classificar([Prato(100, 5), Prato(90, 20), Prato(10, 30), Prato(10, 2)]);
        Assert.Equal([ClasseCardapio.POPULAR, ClasseCardapio.ESTRELA, ClasseCardapio.OPORTUNIDADE, ClasseCardapio.REVER], classes);
    }

    [Fact]
    public void Cardapio_nao_compara_bebida_com_prato()
    {
        var classes = EngenhariaCardapio.Classificar([Prato(50, 30), Prato(50, 20), new("Bebidas", 80, 80 * 7, 80 * 3), new("Bebidas", 80, 80 * 7, 80 * 4)]);
        Assert.Equal(ClasseCardapio.ESTRELA, classes[2]);
        Assert.Equal(ClasseCardapio.POPULAR, classes[3]);
    }

    [Fact]
    public void Cardapio_vazio_ou_com_um_so_produto_nao_quebra()
    {
        Assert.Empty(EngenhariaCardapio.Classificar([]));
        Assert.Equal([ClasseCardapio.ESTRELA], EngenhariaCardapio.Classificar([Prato(1, 10)]));
    }

    [Theory]
    [InlineData(PeriodoPainel.HOJE, 1, 7, 4)]
    [InlineData(PeriodoPainel.SETE_DIAS, 7, 7, 1)]
    [InlineData(PeriodoPainel.QUATRO_SEMANAS, 28, 28, 1)]
    public void Recorte_recua_semanas_inteiras(PeriodoPainel periodo, int dias, int passo, int anteriores)
    {
        var r = RecortePainel.De(periodo, new DateOnly(2026, 12, 25));
        Assert.Equal((dias, passo, anteriores), (r.Dias, r.Passo, r.Anteriores));
        Assert.Equal(0, r.Passo % 7);
    }

    [Fact]
    public void Media_ignora_dias_fechados_e_janelas_sem_historico()
    {
        var media = VendasPainel.Media([
            new() { Recuo = 1, Coberta = true, Faturamento = 100, FaturamentoInteiro = 300, Pessoas = 4 },
            new() { Recuo = 2, Coberta = true, Faturamento = 0, FaturamentoInteiro = 0 },               // casa fechada
            new() { Recuo = 3, Coberta = true, Faturamento = 0, FaturamentoInteiro = 100 },              // abriu mais tarde
            new() { Recuo = 4, Coberta = false, Faturamento = 900, FaturamentoInteiro = 900, Pessoas = 9 }])!;
        Assert.Equal((50m, 200m, 25m), (media.Faturamento, media.FaturamentoInteiro, media.GastoPorPessoa));
        Assert.Null(VendasPainel.Media([new() { Recuo = 1, Coberta = false, FaturamentoInteiro = 10 }]));
    }

    [Fact]
    public void Indicadores_sem_vendas_ficam_vazios()
    {
        var v = new VendasPainel();
        Assert.Equal((null, null, null, null, null), (v.GastoPorPessoa, v.GastoPorMesa, v.Permanencia, v.Cmv, v.TaxaCancelamento));
    }

    private static DesempenhoProduto Prato(decimal quantidade, decimal margem) => new("Pratos", quantidade, quantidade * (margem + 10), quantidade * 10);
}
