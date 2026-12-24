using CashFood.Domain.Comum;
using CashFood.Domain.Cozinha;

namespace CashFood.Tests.Unidade;

public sealed class ComposicaoTests
{
    private const long Carne = 1, Creme = 2, Molho = 3, Prato = 4, Embalagem = 5, Kit = 6;

    // 1 kg de carne a 40,00; 1 L de creme a 20,00. O molho rende 2.000 g; o prato usa 100 g dele, como no exemplo do documento.
    private static Composicao Montar(decimal custoMolho = 0, params FichaTecnica[] extras)
    {
        var produtos = new Componente[]
        {
            new(Carne, "Carne", TipoProduto.INSUMO, UnidadeMedida.KG, 40), new(Creme, "Creme", TipoProduto.INSUMO, UnidadeMedida.L, 20),
            new(Molho, "Estrogonofe base", TipoProduto.PRE_PREPARO, UnidadeMedida.G, custoMolho), new(Prato, "Estrogonofe", TipoProduto.FICHA_TECNICA, UnidadeMedida.UN, 0),
            new(Embalagem, "Embalagem", TipoProduto.MERCADORIA, UnidadeMedida.UN, 1), new(Kit, "Kit", TipoProduto.FICHA_TECNICA, UnidadeMedida.UN, 0)
        }.ToDictionary(p => p.Id);
        var fichas = new FichaTecnica[]
        {
            new(Molho, 2000, [new(Carne, 1500, UnidadeMedida.G, 1.2m), new(Creme, 500, UnidadeMedida.ML, 1)]),
            new(Prato, 1, [new(Molho, 100, UnidadeMedida.G, 1)]),
            new(Kit, 1, [new(Prato, 2, UnidadeMedida.UN, 1), new(Embalagem, 1, UnidadeMedida.UN, 1)])
        }.Concat(extras).ToLookup(f => f.ProdutoId).ToDictionary(g => g.Key, g => g.Last());
        return new Composicao(produtos, fichas);
    }

    [Fact]
    public void Prato_consome_o_pre_preparo_e_nao_os_insumos_dele()
    {
        var consumo = Montar().Explodir(Prato, 3).Valor;
        Assert.Equal([new Consumo(Molho, 300)], consumo);
    }

    [Fact]
    public void Ficha_dentro_de_ficha_multiplica_as_quantidades()
    {
        var consumo = Montar().Explodir(Kit, 2).Valor;
        Assert.Equal([new Consumo(Molho, 400), new Consumo(Embalagem, 2)], consumo);
    }

    [Fact]
    public void Custo_aplica_conversao_de_unidade_e_fator_de_correcao()
    {
        var c = Montar();
        var ficha = new FichaTecnica(Molho, 2000, [new(Carne, 1500, UnidadeMedida.G, 1.2m), new(Creme, 500, UnidadeMedida.ML, 1)]);
        // 1,5 kg × 1,2 × 40 = 72; 0,5 L × 20 = 10.
        Assert.Equal([72m, 10m], c.CustearItens(ficha).Valor);
    }

    [Theory]
    [InlineData("0", "4.1")] // sem produção: receita, 82 / 2000 × 100
    [InlineData("0.05", "5")] // já produzido: custo médio real
    public void Pre_preparo_usa_custo_real_quando_existe(string custoMolho, string esperado) =>
        Assert.Equal(D(esperado), Montar(D(custoMolho)).CustearItens(new FichaTecnica(Prato, 1, [new(Molho, 100, UnidadeMedida.G, 1)])).Valor.Sum());

    private static decimal D(string valor) => decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void Detecta_ciclo_direto_e_indireto()
    {
        var c = Montar();
        Assert.True(c.FormaCiclo(new FichaTecnica(Prato, 1, [new(Prato, 1, UnidadeMedida.UN, 1)])));
        Assert.True(c.FormaCiclo(new FichaTecnica(Prato, 1, [new(Kit, 1, UnidadeMedida.UN, 1)])));
        Assert.False(c.FormaCiclo(new FichaTecnica(Kit, 1, [new(Prato, 1, UnidadeMedida.UN, 1)])));
    }

    [Fact]
    public void Unidade_de_outra_grandeza_e_recusada()
    {
        var r = Montar(0, new FichaTecnica(Prato, 1, [new(Carne, 200, UnidadeMedida.ML, 1)])).Explodir(Prato, 1);
        Assert.Equal("unidade_incompativel", r.Erro!.Codigo);
    }
}
