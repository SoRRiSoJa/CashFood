using CashFood.Domain.Comum;

namespace CashFood.Domain.Cozinha;

/// <summary>Componente da ficha: quantidade líquida; o consumo real aplica o fator de correção.</summary>
public sealed record ItemFicha(long ProdutoId, decimal Quantidade, UnidadeMedida Unidade, decimal FatorCorrecao)
{
    public decimal QuantidadeBruta => Quantidade * FatorCorrecao;
}

/// <summary>Receita vigente: o rendimento está na unidade de estoque do produto principal.</summary>
public sealed record FichaTecnica(long ProdutoId, decimal Rendimento, IReadOnlyList<ItemFicha> Itens);

/// <summary>Dados de produto necessários para custear e explodir a composição.</summary>
public sealed record Componente(long Id, string Descricao, TipoProduto Tipo, UnidadeMedida Unidade, decimal PrecoCusto);

public sealed record Consumo(long ProdutoId, decimal Quantidade);

/// <summary>
/// Grafo de composição dos produtos (BOM recursiva).
/// </summary>
public sealed class Composicao(IReadOnlyDictionary<long, Componente> produtos, IReadOnlyDictionary<long, FichaTecnica> fichas)
{
    /// <summary>
    /// Consumo de estoque para obter <paramref name="quantidade"/> do produto. Desce pelas fichas técnicas
    /// e para em insumo, mercadoria e pré-preparo, que têm saldo próprio.
    /// </summary>
    public Resultado<IReadOnlyList<Consumo>> Explodir(long produtoId, decimal quantidade)
    {
        var total = new SortedDictionary<long, decimal>();
        var erro = Descer(produtoId, quantidade, total, []);
        return erro is not null ? erro : Arredondar(total);
    }

    /// <summary>Consumo para produzir uma receita: explode os itens, não o próprio pré-preparo.</summary>
    public Resultado<IReadOnlyList<Consumo>> ExplodirItens(FichaTecnica ficha, decimal quantidade)
    {
        var total = new SortedDictionary<long, decimal>();
        var erro = DescerItens(ficha, quantidade, total, [ficha.ProdutoId]);
        return erro is not null ? erro : Arredondar(total);
    }

    /// <summary>Custo de cada item, na ordem da ficha. O custo total é a soma.</summary>
    public Resultado<IReadOnlyList<decimal>> CustearItens(FichaTecnica ficha) => CustearItens(ficha, [ficha.ProdutoId]);

    /// <summary>Verdadeiro se a ficha fizer o produto depender dele mesmo.</summary>
    public bool FormaCiclo(FichaTecnica nova)
    {
        var visitados = new HashSet<long>();
        var pilha = new Stack<long>(nova.Itens.Select(i => i.ProdutoId));
        while (pilha.TryPop(out var id))
        {
            if (id == nova.ProdutoId) return true;
            if (!visitados.Add(id) || !fichas.TryGetValue(id, out var ficha)) continue;
            foreach (var item in ficha.Itens) pilha.Push(item.ProdutoId);
        }
        return false;
    }

    private Erro? Descer(long id, decimal quantidade, SortedDictionary<long, decimal> total, HashSet<long> caminho)
    {
        if (!produtos.TryGetValue(id, out var produto)) return Erro.NaoEncontrado($"Produto {id}");
        if (produto.Tipo == TipoProduto.COMBO)
            return Erro.Regra("combo_na_composicao", $"{produto.Descricao} é um combo e não pode compor outro produto.");
        if (produto.Tipo != TipoProduto.FICHA_TECNICA)
        {
            total[id] = total.GetValueOrDefault(id) + quantidade;
            return null;
        }
        if (!fichas.TryGetValue(id, out var ficha))
            return Erro.Regra("sem_ficha", $"{produto.Descricao} não tem ficha técnica vigente.");
        if (!caminho.Add(id)) return Ciclo(produto.Descricao);
        var erro = DescerItens(ficha, quantidade, total, caminho);
        caminho.Remove(id);
        return erro;
    }

    private Erro? DescerItens(FichaTecnica ficha, decimal quantidade, SortedDictionary<long, decimal> total, HashSet<long> caminho)
    {
        var escala = quantidade / ficha.Rendimento;
        foreach (var item in ficha.Itens)
        {
            if (!produtos.TryGetValue(item.ProdutoId, out var componente)) return Erro.NaoEncontrado($"Produto {item.ProdutoId}");
            var convertida = Unidades.Converter(item.QuantidadeBruta, item.Unidade, componente.Unidade);
            if (!convertida.Sucesso) return UnidadeInvalida(componente, item.Unidade);
            if (Descer(item.ProdutoId, convertida.Valor * escala, total, caminho) is { } erro) return erro;
        }
        return null;
    }

    private Resultado<IReadOnlyList<decimal>> CustearItens(FichaTecnica ficha, HashSet<long> caminho)
    {
        var custos = new List<decimal>(ficha.Itens.Count);
        foreach (var item in ficha.Itens)
        {
            if (!produtos.TryGetValue(item.ProdutoId, out var componente)) return Erro.NaoEncontrado($"Produto {item.ProdutoId}");
            var convertida = Unidades.Converter(item.QuantidadeBruta, item.Unidade, componente.Unidade);
            if (!convertida.Sucesso) return UnidadeInvalida(componente, item.Unidade);

            var custoUnitario = componente.PrecoCusto;
            // Pré-preparo já produzido usa o custo médio real; sem produção, ou ficha técnica, usa a receita.
            if ((componente.Tipo == TipoProduto.FICHA_TECNICA || custoUnitario == 0) && fichas.TryGetValue(item.ProdutoId, out var sub))
            {
                if (!caminho.Add(item.ProdutoId)) return Ciclo(componente.Descricao);
                var custosSub = CustearItens(sub, caminho);
                caminho.Remove(item.ProdutoId);
                if (!custosSub.Sucesso) return custosSub;
                custoUnitario = custosSub.Valor.Sum() / sub.Rendimento;
            }
            custos.Add(Math.Round(convertida.Valor * custoUnitario, 4));
        }
        return custos;
    }

    private static Resultado<IReadOnlyList<Consumo>> Arredondar(SortedDictionary<long, decimal> total) =>
        total.Select(t => new Consumo(t.Key, Math.Max(Math.Round(t.Value, 4), 0.0001m))).ToList();

    private static Erro Ciclo(string descricao) =>
        Erro.Regra("ficha_ciclica", $"A composição de {descricao} depende dela mesma.");

    private static Erro UnidadeInvalida(Componente c, UnidadeMedida unidade) =>
        Erro.Regra("unidade_incompativel", $"{c.Descricao} é controlado em {c.Unidade} e não pode ser usado em {unidade}.");
}
