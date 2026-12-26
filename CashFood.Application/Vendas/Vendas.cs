using CashFood.Application.Caixas;
using CashFood.Application.Cozinha;
using CashFood.Application.Estoque;
using CashFood.Application.Financeiro;
using CashFood.Application.Produtos;
using CashFood.Domain.Cadastros;
using CashFood.Domain.Cozinha;
using CashFood.Domain.Financeiro;
using CashFood.Domain.Vendas;

namespace CashFood.Application.Vendas;

public enum StatusMesa { LIVRE, OCUPADA, CONTA_PEDIDA }

public sealed class MesaMapa
{
    public long MesaId { get; init; }
    public int Numero { get; init; }
    public int Capacidade { get; init; }
    public long? VendaId { get; init; }
    public int? NumeroPax { get; init; }
    public DateTime? AbertaEm { get; init; }
    public DateTime? ContaSolicitadaEm { get; init; }
    public string? Cliente { get; init; }
    public decimal Total { get; init; }
    public decimal Recebido { get; init; }
    public StatusMesa Status => VendaId is null ? StatusMesa.LIVRE : ContaSolicitadaEm is null ? StatusMesa.OCUPADA : StatusMesa.CONTA_PEDIDA;
}

public sealed class VendaItemDto
{
    public long Id { get; init; }
    public long ProdutoId { get; init; }
    public string CodigoReferencia { get; init; } = "";
    public string Produto { get; init; } = "";
    public decimal Quantidade { get; init; }
    public decimal QuantidadePaga { get; init; }
    public decimal PrecoUnitario { get; init; }
    public string? Observacao { get; init; }
    public string? Escolhas { get; init; }
    public bool Cancelado { get; init; }
    public DateTime LancadoEm { get; init; }
    public string Usuario { get; init; } = "";
    public decimal Subtotal => Cancelado ? 0 : Dinheiro.Arredondar(Quantidade * PrecoUnitario);
    public decimal QuantidadeAberta => Quantidade - QuantidadePaga;
}

public sealed class VendaCabecalho
{
    public long Id { get; init; }
    public CanalVenda Canal { get; init; }
    public long? MesaId { get; init; }
    public int? Mesa { get; init; }
    public int NumeroPax { get; init; }
    public decimal TaxaEntrega { get; init; }
    public long? ClienteId { get; init; }
    public string? Cliente { get; init; }
    public StatusVenda Status { get; init; }
    public DateTime AbertaEm { get; init; }
    public DateTime? ContaSolicitadaEm { get; init; }
    public DateTime? FechadaEm { get; init; }
    public string Usuario { get; init; } = "";
}

public sealed class PagamentoDto
{
    public string MeioPagamento { get; init; } = "";
    public int Parcelas { get; init; }
    public decimal Valor { get; init; }
}

public sealed record VendaDto(VendaCabecalho Venda, IReadOnlyList<VendaItemDto> Itens, IReadOnlyList<PagamentoDto> Pagamentos)
{
    public decimal Total => Itens.Sum(i => i.Subtotal) + Venda.TaxaEntrega;
    public decimal Recebido => Pagamentos.Sum(p => p.Valor);
    public decimal Saldo => Total - Recebido;
}

public sealed record Escolha(long ProdutoId, decimal Quantidade);

public interface IVendaRepository
{
    Task<IReadOnlyList<MesaMapa>> MapaAsync(CancellationToken ct);
    Task<VendaDto?> ObterAsync(long id, CancellationToken ct);
    /// <summary>Carrega travando as vendas em ordem de id.</summary>
    Task<IReadOnlyDictionary<long, Venda>> TravarAsync(long[] ids, CancellationToken ct);
    /// <summary>Trava a mesa e informa se existe e se há venda aberta nela.</summary>
    Task<(bool Existe, long? VendaId)> SituacaoMesaAsync(long mesaId, CancellationToken ct);
    Task<long> AbrirAsync(long mesaId, long caixaId, int numeroPax, long? clienteId, CancellationToken ct);
    /// <summary>Venda sem mesa e sem ocupantes.</summary>
    Task<long> AbrirEntregaAsync(long caixaId, decimal taxa, long clienteId, CancellationToken ct);
    Task<long> InserirItemAsync(long vendaId, long produtoId, decimal quantidade, decimal preco, string? observacao, IReadOnlyList<Escolha> escolhas, CancellationToken ct);
    Task GravarCustoAsync(long itemId, decimal custoUnitario, CancellationToken ct);
    Task<decimal> CustoUnitarioAsync(long itemId, CancellationToken ct);
    Task<IReadOnlyList<Escolha>> EscolhasAsync(long itemId, CancellationToken ct);
    Task AlterarQuantidadeAsync(long itemId, decimal quantidade, CancellationToken ct);
    Task CancelarItemAsync(long itemId, CancellationToken ct);
    Task MoverItemAsync(long itemId, long vendaDestinoId, CancellationToken ct);
    Task MudarMesaAsync(long vendaId, long mesaId, CancellationToken ct);
    Task IdentificarClienteAsync(long vendaId, long? clienteId, CancellationToken ct);
    Task SolicitarContaAsync(long vendaId, bool solicitada, CancellationToken ct);
    Task MarcarPagoAsync(long itemId, decimal quantidade, CancellationToken ct);
    Task EncerrarAsync(long vendaId, StatusVenda status, decimal total, CancellationToken ct);
}

public sealed record ObterMapaMesas : IQuery<IReadOnlyList<MesaMapa>>;
public sealed record ObterVenda(long Id) : IQuery<VendaDto>;
public sealed record AbrirMesa(long MesaId, int NumeroPax, long? ClienteId = null) : ICommand<long>;
public sealed record ItemConsumo(long? ProdutoId, string? Codigo, decimal Quantidade, string? Observacao = null, IReadOnlyList<long>? Escolhas = null);
public sealed record RegistrarConsumo(long VendaId, IReadOnlyList<ItemConsumo> Itens, Guid? ChaveIdempotencia = null) : ICommand<Nada>, IIdempotente;
public sealed record AlterarQuantidadeItem(long VendaId, long ItemId, decimal Quantidade) : ICommand<Nada>;
public sealed record CancelarItem(long VendaId, long ItemId) : ICommand<Nada>;
public sealed record TransferirMesa(long VendaId, long MesaDestinoId) : ICommand<Nada>;
public sealed record TransferirItem(long VendaId, long ItemId, long VendaDestinoId, decimal? Quantidade = null) : ICommand<Nada>;
public sealed record IdentificarCliente(long VendaId, long? ClienteId) : ICommand<Nada>;
public sealed record SolicitarConta(long VendaId, bool Solicitada = true) : ICommand<Nada>;
public sealed record ItemPago(long ItemId, decimal Quantidade);

/// <summary>
/// RF_F19 e RF_F20. Com itens, cobra os itens marcados; com valor, é pagamento avulso; sem nenhum dos dois, cobra o saldo.
/// </summary>
public sealed record RegistrarPagamento(long VendaId, long MeioPagamentoId, decimal? Valor = null, IReadOnlyList<ItemPago>? Itens = null, int Parcelas = 1,
    decimal? ValorEntregue = null, bool FecharAoQuitar = true, Guid? ChaveIdempotencia = null) : ICommand<PagamentoRealizado>, IIdempotente;
public sealed record PagamentoRealizado(decimal ValorPago, decimal Troco, decimal Saldo, bool MesaFechada);

/// <summary>Fecha a mesa sem saldo; sem consumo, a venda é cancelada.</summary>
public sealed record FecharMesa(long VendaId) : ICommand<Nada>;

public sealed class AbrirMesaValidator : AbstractValidator<AbrirMesa>
{
    public AbrirMesaValidator()
    {
        RuleFor(c => c.MesaId).GreaterThan(0);
        RuleFor(c => c.NumeroPax).InclusiveBetween(1, 200).WithMessage("Informe o número de ocupantes.");
    }
}

public sealed class RegistrarConsumoValidator : AbstractValidator<RegistrarConsumo>
{
    public RegistrarConsumoValidator()
    {
        RuleFor(c => c.Itens).NotEmpty().WithMessage("Adicione ao menos um item.");
        RuleForEach(c => c.Itens).ChildRules(i =>
        {
            i.RuleFor(x => x).Must(x => x.ProdutoId is > 0 || !string.IsNullOrWhiteSpace(x.Codigo)).WithName("Produto")
                .WithMessage("Selecione um produto ou informe um código.");
            i.RuleFor(x => x.Quantidade).GreaterThan(0).LessThanOrEqualTo(9999);
            i.RuleFor(x => x.Observacao).MaximumLength(200);
        });
    }
}

public sealed class AlterarQuantidadeItemValidator : AbstractValidator<AlterarQuantidadeItem>
{
    public AlterarQuantidadeItemValidator() => RuleFor(c => c.Quantidade).GreaterThan(0).LessThanOrEqualTo(9999);
}

public sealed class TransferirItemValidator : AbstractValidator<TransferirItem>
{
    public TransferirItemValidator()
    {
        RuleFor(c => c.VendaDestinoId).GreaterThan(0).NotEqual(c => c.VendaId).WithMessage("Selecione outra mesa ocupada.");
        RuleFor(c => c.Quantidade).GreaterThan(0).When(c => c.Quantidade is not null);
    }
}

public sealed class RegistrarPagamentoValidator : AbstractValidator<RegistrarPagamento>
{
    public RegistrarPagamentoValidator()
    {
        RuleFor(c => c.MeioPagamentoId).GreaterThan(0).WithMessage("Selecione a forma de pagamento.");
        RuleFor(c => c.Valor).GreaterThan(0).PrecisionScale(14, 2, true).When(c => c.Valor is not null);
        RuleFor(c => c.Itens).Must(i => i!.Select(x => x.ItemId).Distinct().Count() == i!.Count).When(c => c.Itens is not null).WithMessage("Item repetido no pagamento.");
        RuleFor(c => c.Valor).Null().When(c => c.Itens is { Count: > 0 }).WithMessage("Informe os itens ou o valor, não os dois.");
        RuleFor(c => c.Parcelas).InclusiveBetween(1, 24);
    }
}

public sealed class VendaHandlers(IVendaRepository vendas, ICaixaRepository caixas, ICozinhaRepository cozinha, IProdutoRepository produtos,
    ITituloRepository titulos, EstoqueServico estoque, IRelogio relogio) :
    IRequestHandler<ObterMapaMesas, Resultado<IReadOnlyList<MesaMapa>>>,
    IRequestHandler<ObterVenda, Resultado<VendaDto>>,
    IRequestHandler<AbrirMesa, Resultado<long>>,
    IRequestHandler<RegistrarConsumo, Resultado<Nada>>,
    IRequestHandler<AlterarQuantidadeItem, Resultado<Nada>>,
    IRequestHandler<CancelarItem, Resultado<Nada>>,
    IRequestHandler<TransferirMesa, Resultado<Nada>>,
    IRequestHandler<TransferirItem, Resultado<Nada>>,
    IRequestHandler<IdentificarCliente, Resultado<Nada>>,
    IRequestHandler<SolicitarConta, Resultado<Nada>>,
    IRequestHandler<RegistrarPagamento, Resultado<PagamentoRealizado>>,
    IRequestHandler<FecharMesa, Resultado<Nada>>
{
    public async Task<Resultado<IReadOnlyList<MesaMapa>>> Handle(ObterMapaMesas q, CancellationToken ct) => Resultado.De(await vendas.MapaAsync(ct));

    public async Task<Resultado<VendaDto>> Handle(ObterVenda q, CancellationToken ct) => await vendas.ObterAsync(q.Id, ct) is { } v ? v : Erro.NaoEncontrado("Venda");

    /// <summary>RF_F12.</summary>
    public async Task<Resultado<long>> Handle(AbrirMesa c, CancellationToken ct)
    {
        if (await caixas.AbertoAsync(exclusivo: false, ct) is not { } caixa) return CaixaHandlers.SemCaixa;
        var mesa = await vendas.SituacaoMesaAsync(c.MesaId, ct);
        if (!mesa.Existe) return Erro.NaoEncontrado("Mesa");
        if (mesa.VendaId is not null) return Erro.Conflito("mesa_ocupada", "Esta mesa já está ocupada.");
        return await vendas.AbrirAsync(c.MesaId, caixa.Id, c.NumeroPax, c.ClienteId, ct);
    }

    /// <summary>RF_F15.</summary>
    public async Task<Resultado<Nada>> Handle(RegistrarConsumo c, CancellationToken ct)
    {
        var venda = await AbertaAsync(c.VendaId, ct);
        if (!venda.Sucesso) return venda.Erro!;
        if (venda.Valor.ExigirAlteravel() is { } saiu) return saiu;
        var grafo = await cozinha.CarregarGrafoAsync(ct);

        foreach (var item in c.Itens)
        {
            var produto = await LocalizarAsync(item, ct);
            if (!produto.Sucesso) return produto.Erro!;
            var p = produto.Valor;

            IReadOnlyList<Escolha> escolhas = [];
            var preco = p.PrecoVenda;
            if (p.Tipo == TipoProduto.COMBO)
            {
                var combo = await EscolherAsync(p, item.Escolhas ?? [], ct);
                if (!combo.Sucesso) return combo.Erro!;
                (escolhas, var adicional) = combo.Valor;
                preco += adicional;
            }
            var itemId = await vendas.InserirItemAsync(c.VendaId, p.Id, item.Quantidade, preco, item.Observacao, escolhas, ct);
            var custo = await BaixarItemAsync(grafo, p.Id, itemId, item.Quantidade, escolhas, ct);
            if (!custo.Sucesso) return custo.Erro!;
            await vendas.GravarCustoAsync(itemId, Math.Round(custo.Valor / item.Quantidade, 6), ct);
        }
        return Nada.Valor;
    }

    /// <summary>RF_F17.</summary>
    public async Task<Resultado<Nada>> Handle(AlterarQuantidadeItem c, CancellationToken ct)
    {
        var venda = await AbertaAsync(c.VendaId, ct);
        if (!venda.Sucesso) return venda.Erro!;
        var alteravel = venda.Valor.ItemAlteravel(c.ItemId);
        if (!alteravel.Sucesso) return alteravel.Erro!;
        var item = alteravel.Valor;
        if (c.Quantidade == item.Quantidade) return Nada.Valor;

        if (c.Quantidade < item.Quantidade)
        {
            if (venda.Valor.ValidarReducao(item, c.Quantidade) is { } erro) return erro;
            var estorno = await estoque.EstornarItemAsync(item.Id, (item.Quantidade - c.Quantidade) / item.Quantidade, "Redução de quantidade", ct);
            if (!estorno.Sucesso) return estorno;
        }
        else
        {
            var acrescimo = c.Quantidade - item.Quantidade;
            var custoAnterior = await vendas.CustoUnitarioAsync(item.Id, ct);
            var custo = await BaixarItemAsync(await cozinha.CarregarGrafoAsync(ct), item.ProdutoId, item.Id, acrescimo, await vendas.EscolhasAsync(item.Id, ct), ct);
            if (!custo.Sucesso) return custo.Erro!;
            await vendas.GravarCustoAsync(item.Id, Math.Round((custoAnterior * item.Quantidade + custo.Valor) / c.Quantidade, 6), ct);
        }
        await vendas.AlterarQuantidadeAsync(item.Id, c.Quantidade, ct);
        return Nada.Valor;
    }

    /// <summary>RF_F16.</summary>
    public async Task<Resultado<Nada>> Handle(CancelarItem c, CancellationToken ct)
    {
        var venda = await AbertaAsync(c.VendaId, ct);
        if (!venda.Sucesso) return venda.Erro!;
        var item = venda.Valor.ItemAlteravel(c.ItemId);
        if (!item.Sucesso) return item.Erro!;
        if (venda.Valor.ValidarReducao(item.Valor, 0) is { } erro) return erro;
        var estorno = await estoque.EstornarItemAsync(c.ItemId, 1, "Item cancelado", ct);
        if (!estorno.Sucesso) return estorno;
        await vendas.CancelarItemAsync(c.ItemId, ct);
        return Nada.Valor;
    }

    /// <summary>RF_F13.</summary>
    public async Task<Resultado<Nada>> Handle(TransferirMesa c, CancellationToken ct)
    {
        var venda = await AbertaAsync(c.VendaId, ct);
        if (!venda.Sucesso) return venda.Erro!;
        if (venda.Valor.ExigirSalao() is { } entrega) return entrega;
        var destino = await vendas.SituacaoMesaAsync(c.MesaDestinoId, ct);
        if (!destino.Existe) return Erro.NaoEncontrado("Mesa de destino");
        if (destino.VendaId is not null) return Erro.Conflito("mesa_ocupada", "A mesa de destino está ocupada.");
        await vendas.MudarMesaAsync(c.VendaId, c.MesaDestinoId, ct);
        return Nada.Valor;
    }

    /// <summary>RF_F14. Transferência parcial divide o item: estorna na origem e lança no destino pelo mesmo preço.</summary>
    public async Task<Resultado<Nada>> Handle(TransferirItem c, CancellationToken ct)
    {
        var travadas = await vendas.TravarAsync([c.VendaId, c.VendaDestinoId], ct);
        if (!travadas.TryGetValue(c.VendaId, out var origem) || !travadas.TryGetValue(c.VendaDestinoId, out var destino)) return Erro.NaoEncontrado("Mesa");
        if ((destino.ExigirAberta() ?? destino.ExigirSalao() ?? origem.ExigirSalao()) is { } recusa) return recusa;
        var alteravel = origem.ItemAlteravel(c.ItemId);
        if (!alteravel.Sucesso) return alteravel.Erro!;
        var item = alteravel.Valor;
        var quantidade = c.Quantidade ?? item.Quantidade;
        if (quantidade > item.Quantidade) return Erro.Regra("quantidade_invalida", "A quantidade é maior que a lançada.");
        if (origem.ValidarReducao(item, item.Quantidade - quantidade) is { } erro) return erro;

        if (quantidade == item.Quantidade)
        {
            await vendas.MoverItemAsync(item.Id, c.VendaDestinoId, ct);
            return Nada.Valor;
        }

        var escolhas = await vendas.EscolhasAsync(item.Id, ct);
        var estorno = await estoque.EstornarItemAsync(item.Id, quantidade / item.Quantidade, "Transferência parcial", ct);
        if (!estorno.Sucesso) return estorno;
        await vendas.AlterarQuantidadeAsync(item.Id, item.Quantidade - quantidade, ct);
        var novoId = await vendas.InserirItemAsync(c.VendaDestinoId, item.ProdutoId, quantidade, item.PrecoUnitario, null, escolhas, ct);
        var custo = await BaixarItemAsync(await cozinha.CarregarGrafoAsync(ct), item.ProdutoId, novoId, quantidade, escolhas, ct);
        if (!custo.Sucesso) return custo.Erro!;
        await vendas.GravarCustoAsync(novoId, Math.Round(custo.Valor / quantidade, 6), ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(IdentificarCliente c, CancellationToken ct)
    {
        var venda = await AbertaAsync(c.VendaId, ct);
        if (!venda.Sucesso) return venda.Erro!;
        await vendas.IdentificarClienteAsync(c.VendaId, c.ClienteId, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<Nada>> Handle(SolicitarConta c, CancellationToken ct)
    {
        var venda = await AbertaAsync(c.VendaId, ct);
        if (!venda.Sucesso) return venda.Erro!;
        if (venda.Valor.ExigirSalao() is { } entrega) return entrega;
        await vendas.SolicitarContaAsync(c.VendaId, c.Solicitada, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<PagamentoRealizado>> Handle(RegistrarPagamento c, CancellationToken ct)
    {
        if (await caixas.AbertoAsync(exclusivo: false, ct) is not { } caixa) return CaixaHandlers.SemCaixa;
        var aberta = await AbertaAsync(c.VendaId, ct);
        if (!aberta.Sucesso) return aberta.Erro!;
        var venda = aberta.Valor;
        if (await titulos.MeioAsync(c.MeioPagamentoId, ct) is not { } meio) return Erro.NaoEncontrado("Forma de pagamento");
        if (venda.Saldo <= 0) return Erro.Regra("sem_saldo", "Não há saldo a pagar.");

        var valor = c.Valor ?? venda.Saldo;
        if (c.Itens is { Count: > 0 } itens)
        {
            var parcial = venda.TotalizarParcial([.. itens.Select(i => (i.ItemId, i.Quantidade))]);
            if (!parcial.Sucesso) return parcial.Erro!;
            valor = parcial.Valor;
        }
        if (valor > venda.Saldo) return Erro.Regra("acima_do_saldo", $"O valor é maior que o saldo (R$ {venda.Saldo:N2}).");
        if (c.ValorEntregue is { } entregue && meio.Tipo == TipoMeioPagamento.DINHEIRO && entregue < valor)
            return Erro.Regra("valor_insuficiente", $"O valor entregue é menor que o total a pagar (R$ {valor:N2}).");

        // RF_F32 e RF_F3: gera a conta a receber e já quita quando o meio não tem prazo.
        var gerados = Titulo.DeVenda(meio, valor, c.Parcelas, relogio.Hoje, meio.Descricao, $"Venda {c.VendaId}", caixa.Id, c.VendaId);
        if (!gerados.Sucesso) return gerados.Erro!;
        foreach (var titulo in gerados.Valor) await titulos.InserirAsync(titulo, ct);
        foreach (var item in c.Itens ?? []) await vendas.MarcarPagoAsync(item.ItemId, item.Quantidade, ct);

        var saldo = venda.Saldo - valor;
        var fechar = saldo == 0 && c.FecharAoQuitar && venda.PodeEncerrar;
        if (fechar) await vendas.EncerrarAsync(c.VendaId, StatusVenda.FECHADA, venda.Total, ct);
        var troco = meio.Tipo == TipoMeioPagamento.DINHEIRO && c.ValorEntregue is { } e ? e - valor : 0;
        return new PagamentoRealizado(valor, troco, saldo, fechar);
    }

    public async Task<Resultado<Nada>> Handle(FecharMesa c, CancellationToken ct)
    {
        var venda = await AbertaAsync(c.VendaId, ct);
        if (!venda.Sucesso) return venda.Erro!;
        if (venda.Valor.ExigirSalao() is { } entrega) return entrega;
        if (venda.Valor.Saldo > 0) return Erro.Regra("saldo_pendente", $"Falta receber R$ {venda.Valor.Saldo:N2} para fechar a mesa.");
        await vendas.EncerrarAsync(c.VendaId, venda.Valor.Total == 0 ? StatusVenda.CANCELADA : StatusVenda.FECHADA, venda.Valor.Total, ct);
        return Nada.Valor;
    }

    private async Task<Resultado<Venda>> AbertaAsync(long id, CancellationToken ct)
    {
        if (!(await vendas.TravarAsync([id], ct)).TryGetValue(id, out var venda)) return Erro.NaoEncontrado("Venda");
        return venda.ExigirAberta() is { } erro ? erro : venda;
    }

    private async Task<Resultado<Produto>> LocalizarAsync(ItemConsumo item, CancellationToken ct)
    {
        var id = item.ProdutoId ?? (await produtos.ListarAsync(new FiltroProduto(item.Codigo!.Trim()), new Paginacao(1, 200), ct)).Itens
            .FirstOrDefault(p => p.CodigoReferencia.Equals(item.Codigo!.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;
        var produto = id is { } i ? await produtos.BuscarAsync(i, ct) : null;
        if (produto is not { Ativo: true }) return Erro.NaoEncontrado("Produto");
        if (produto.Tipo is TipoProduto.INSUMO or TipoProduto.PRE_PREPARO)
            return Erro.Regra("produto_nao_vendavel", $"{produto.Descricao} é de uso interno e não pode ser vendido.");
        return produto.PrecoVenda > 0 ? produto : Erro.Regra("sem_preco", $"{produto.Descricao} está sem preço de venda.");
    }

    // Etapa com uma só opção é automática; nas demais o cliente escolhe exatamente uma.
    private async Task<Resultado<(IReadOnlyList<Escolha>, decimal)>> EscolherAsync(Produto combo, IReadOnlyList<long> escolhidos, CancellationToken ct)
    {
        var itens = await cozinha.ItensComboAsync(combo.Id, ct);
        if (itens.Count == 0) return Erro.Regra("combo_sem_itens", $"{combo.Descricao} não tem itens cadastrados.");
        var escolhas = new List<Escolha>();
        decimal adicional = 0;
        foreach (var etapa in itens.GroupBy(i => i.Etapa))
        {
            var opcoes = etapa.ToList();
            var marcadas = opcoes.Count == 1 ? opcoes : opcoes.Where(o => escolhidos.Contains(o.ProdutoId)).ToList();
            if (marcadas.Count != 1) return Erro.Regra("escolha_invalida", $"{combo.Descricao}: escolha uma opção em \"{opcoes[0].EtapaDescricao}\".");
            escolhas.Add(new Escolha(marcadas[0].ProdutoId, marcadas[0].Quantidade));
            adicional += marcadas[0].ValorAdicional;
        }
        return (escolhas, adicional);
    }

    /// <summary>Explode a composição, baixa o estoque e devolve o custo.</summary>
    private async Task<Resultado<decimal>> BaixarItemAsync(GrafoCozinha grafo, long produtoId, long itemId, decimal quantidade, IReadOnlyList<Escolha> escolhas, CancellationToken ct)
    {
        IEnumerable<(long Id, decimal Quantidade)> partes = escolhas.Count > 0 ? escolhas.Select(e => (e.ProdutoId, e.Quantidade * quantidade)) : [(produtoId, quantidade)];
        var total = new SortedDictionary<long, decimal>();
        foreach (var (id, qtde) in partes)
        {
            var consumos = grafo.Composicao.Explodir(id, qtde);
            if (!consumos.Sucesso) return consumos.Erro!;
            foreach (var consumo in consumos.Valor) total[consumo.ProdutoId] = total.GetValueOrDefault(consumo.ProdutoId) + consumo.Quantidade;
        }
        return await estoque.BaixarAsync([.. total.Select(t => new Consumo(t.Key, t.Value))], OrigemMovimento.VENDA, ct, vendaItemId: itemId);
    }
}
