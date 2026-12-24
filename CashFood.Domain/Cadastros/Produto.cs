using CashFood.Domain.Comum;

namespace CashFood.Domain.Cadastros;

public sealed class Produto
{
    public long Id { get; init; }
    public string CodigoReferencia { get; init; } = "";
    public string Descricao { get; init; } = "";
    public TipoProduto Tipo { get; init; }
    public UnidadeMedida UnidadeMedida { get; init; }
    public decimal PrecoCusto { get; private set; }
    public decimal PrecoVenda { get; init; }
    public decimal EstoqueAtual { get; private set; }
    public bool Ativo { get; init; } = true;

    /// <summary>Ficha técnica e combo não têm saldo próprio: a saída explode a composição.</summary>
    public bool ControlaEstoque => Tipo is TipoProduto.INSUMO or TipoProduto.MERCADORIA or TipoProduto.PRE_PREPARO;

    public static bool AceitaFicha(TipoProduto tipo) => tipo is TipoProduto.PRE_PREPARO or TipoProduto.FICHA_TECNICA;

    /// <summary>Entrada com custo: recalcula o custo médio ponderado.</summary>
    public Resultado<Nada> DarEntrada(decimal quantidade, decimal custoUnitario)
    {
        if (!ControlaEstoque) return SemEstoque();
        if (quantidade <= 0) return Erro.Regra("quantidade_invalida", "A quantidade deve ser maior que zero.");
        PrecoCusto = CustoMedio(EstoqueAtual, PrecoCusto, quantidade, custoUnitario);
        EstoqueAtual += quantidade;
        return Nada.Valor;
    }

    /// <summary>Entrada sem efeito no custo (estorno, ajuste).</summary>
    public Resultado<Nada> Devolver(decimal quantidade)
    {
        if (!ControlaEstoque) return SemEstoque();
        if (quantidade <= 0) return Erro.Regra("quantidade_invalida", "A quantidade deve ser maior que zero.");
        EstoqueAtual += quantidade;
        return Nada.Valor;
    }

    public Resultado<Nada> DarSaida(decimal quantidade)
    {
        if (!ControlaEstoque) return SemEstoque();
        if (quantidade <= 0) return Erro.Regra("quantidade_invalida", "A quantidade deve ser maior que zero.");
        if (quantidade > EstoqueAtual)
            return Erro.Regra("estoque_insuficiente",
                $"Estoque insuficiente de {Descricao}: necessário {quantidade:0.####} {UnidadeMedida}, disponível {EstoqueAtual:0.####} {UnidadeMedida}.");
        EstoqueAtual -= quantidade;
        return Nada.Valor;
    }

    public static decimal CustoMedio(decimal saldo, decimal custoAtual, decimal entrada, decimal custoEntrada) =>
        saldo <= 0 ? Math.Round(custoEntrada, 6) : Math.Round((saldo * custoAtual + entrada * custoEntrada) / (saldo + entrada), 6);

    private Erro SemEstoque() => Erro.Regra("produto_sem_estoque", $"{Descricao} não tem estoque próprio: a baixa ocorre pela composição.");
}
