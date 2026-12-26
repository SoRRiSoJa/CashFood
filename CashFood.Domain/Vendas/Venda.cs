using CashFood.Domain.Comum;

namespace CashFood.Domain.Vendas;

public sealed class ItemVenda
{
    public long Id { get; init; }
    public long ProdutoId { get; init; }
    public decimal Quantidade { get; init; }
    public decimal QuantidadePaga { get; init; }
    public decimal PrecoUnitario { get; init; }
    public bool Cancelado { get; init; }

    public decimal Subtotal => Cancelado ? 0 : Dinheiro.Arredondar(Quantidade * PrecoUnitario);
}

public sealed class Venda
{
    public long Id { get; init; }
    public CanalVenda Canal { get; init; }
    public long? MesaId { get; init; }
    public long CaixaId { get; init; }
    public long? ClienteId { get; init; }
    public StatusVenda Status { get; init; }
    public decimal Recebido { get; init; }
    public IReadOnlyList<ItemVenda> Itens { get; set; } = [];

    /// <summary>Só nas vendas para entrega.</summary>
    public StatusEntrega? StatusEntrega { get; init; }
    public decimal TaxaEntrega { get; init; }

    public decimal Total => Itens.Sum(i => i.Subtotal) + TaxaEntrega;
    public decimal Saldo => Total - Recebido;

    public Erro? ExigirAberta() => Status == StatusVenda.ABERTA
        ? null
        : Erro.Regra("venda_encerrada", Canal == CanalVenda.ENTREGA ? "Este pedido já foi encerrado." : "Esta mesa já foi fechada. Abra a mesa para registrar consumo.");

    /// <summary>Consumo não muda depois que o pedido sai da loja.</summary>
    public Erro? ExigirAlteravel() => ExigirAberta() ?? (StatusEntrega is Comum.StatusEntrega.EM_ROTA or Comum.StatusEntrega.ENTREGUE
        ? Erro.Regra("pedido_saiu", "O pedido já saiu para entrega e não pode mais ser alterado.")
        : null);

    /// <summary>Mudar de mesa, pedir a conta e fechar são operações do salão.</summary>
    public Erro? ExigirSalao() => Canal == CanalVenda.SALAO ? null : Erro.Regra("venda_entrega", "Esta venda é uma entrega. Use a tela Entregas.");

    /// <summary>Entrega paga antes só encerra quando chega ao cliente.</summary>
    public bool PodeEncerrar => Canal == CanalVenda.SALAO || StatusEntrega == Comum.StatusEntrega.ENTREGUE;

    /// <summary>Item que ainda pode ser alterado ou transferido.</summary>
    public Resultado<ItemVenda> ItemAlteravel(long itemId)
    {
        if (ExigirAlteravel() is { } erro) return erro;
        var item = Itens.FirstOrDefault(i => i.Id == itemId && !i.Cancelado);
        return item is null ? Erro.NaoEncontrado("Item") : item;
    }

    /// <summary>
    /// Impede que o total fique abaixo do que o cliente já pagou, e que quantidade já paga seja removida.
    /// </summary>
    public Erro? ValidarReducao(ItemVenda item, decimal novaQuantidade)
    {
        if (novaQuantidade < item.QuantidadePaga)
            return Erro.Regra("item_pago", $"{item.QuantidadePaga:0.####} unidade(s) deste item já foram pagas.");
        var novoTotal = Total - item.Subtotal + Dinheiro.Arredondar(novaQuantidade * item.PrecoUnitario);
        return novoTotal < Recebido
            ? Erro.Regra("abaixo_do_recebido", $"O total ficaria abaixo do valor já recebido (R$ {Recebido:N2}).")
            : null;
    }

    /// <summary>Total dos itens marcados para pagamento parcial, limitado ao saldo.</summary>
    public Resultado<decimal> TotalizarParcial(IReadOnlyCollection<(long ItemId, decimal Quantidade)> selecao)
    {
        decimal soma = 0;
        foreach (var (itemId, quantidade) in selecao)
        {
            var item = Itens.FirstOrDefault(i => i.Id == itemId && !i.Cancelado);
            if (item is null) return Erro.NaoEncontrado("Item");
            if (quantidade <= 0 || quantidade > item.Quantidade - item.QuantidadePaga)
                return Erro.Regra("quantidade_invalida", "Quantidade a pagar maior que a quantidade em aberto do item.");
            // Diferença entre acumulados: pagar em partes fecha exatamente no subtotal, sem sobra de centavo.
            soma += Dinheiro.Arredondar((item.QuantidadePaga + quantidade) * item.PrecoUnitario)
                  - Dinheiro.Arredondar(item.QuantidadePaga * item.PrecoUnitario);
        }
        return Math.Min(soma, Saldo);
    }
}

public static class Dinheiro
{
    public static decimal Arredondar(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    /// <summary>Divide em parcelas; a diferença de centavos fica na última.</summary>
    public static IReadOnlyList<decimal> Parcelar(decimal valor, int parcelas)
    {
        var parcela = Math.Floor(valor / parcelas * 100) / 100;
        var lista = Enumerable.Repeat(parcela, parcelas).ToArray();
        lista[^1] = valor - parcela * (parcelas - 1);
        return lista;
    }
}
