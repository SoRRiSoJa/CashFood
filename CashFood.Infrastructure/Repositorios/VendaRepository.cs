using CashFood.Application.Vendas;
using CashFood.Domain.Vendas;

namespace CashFood.Infrastructure.Repositorios;

public sealed class VendaRepository(SessaoDb db, IUsuarioAtual usuario) : IVendaRepository
{
    public Task<IReadOnlyList<MesaMapa>> MapaAsync(CancellationToken ct) => db.ListarAsync<MesaMapa>("""
        select m.id as mesa_id, m.numero, m.capacidade, v.id as venda_id, v.numero_pax, v.aberta_em, v.conta_solicitada_em, p.nome as cliente,
               coalesce((select sum(round(i.quantidade * i.preco_unitario, 2)) from venda_item i where i.venda_id = v.id and not i.cancelado), 0) as total,
               coalesce((select sum(t.valor_bruto) from titulo t where t.venda_id = v.id and t.status <> 'CANCELADO'), 0) as recebido
          from mesa m left join venda v on v.mesa_id = m.id and v.status = 'ABERTA' left join pessoa p on p.id = v.cliente_id
         where m.ativo order by m.numero
        """, null, ct);

    public async Task<VendaDto?> ObterAsync(long id, CancellationToken ct)
    {
        var venda = await db.ObterAsync<VendaCabecalho>("""
            select v.id, v.canal, v.mesa_id, m.numero as mesa, v.numero_pax, v.taxa_entrega, v.cliente_id, p.nome as cliente, v.status, v.aberta_em, v.conta_solicitada_em, v.fechada_em, u.login as usuario
              from venda v left join mesa m on m.id = v.mesa_id join usuario u on u.id = v.usuario_id left join pessoa p on p.id = v.cliente_id where v.id = @id
            """, new { id }, ct);
        if (venda is null) return null;
        var itens = await db.ListarAsync<VendaItemDto>("""
            select i.id, i.produto_id, p.codigo_referencia, p.descricao as produto, i.quantidade, i.quantidade_paga, i.preco_unitario, i.observacao, i.cancelado, i.lancado_em,
                   u.login as usuario,
                   (select string_agg(pe.descricao, ', ' order by pe.descricao) from venda_item_escolha e join produto pe on pe.id = e.produto_id where e.venda_item_id = i.id) as escolhas
              from venda_item i join produto p on p.id = i.produto_id join usuario u on u.id = i.usuario_id where i.venda_id = @id order by i.id
            """, new { id }, ct);
        var pagamentos = await db.ListarAsync<PagamentoDto>("""
            select m.descricao as meio_pagamento, max(t.total_parcelas) as parcelas, sum(t.valor_bruto) as valor
              from titulo t join meio_pagamento m on m.id = t.meio_pagamento_id where t.venda_id = @id and t.status <> 'CANCELADO' group by m.id, t.criado_em order by t.criado_em
            """, new { id }, ct);
        return new VendaDto(venda, itens, pagamentos);
    }

    public async Task<IReadOnlyDictionary<long, Venda>> TravarAsync(long[] ids, CancellationToken ct)
    {
        await db.ListarAsync<long>("select id from venda where id = any(@ids) order by id for update", new { ids }, ct);
        // Lido depois da trava: enxerga o que a transação concorrente acabou de confirmar.
        var vendas = await db.ListarAsync<Venda>("""
            select v.id, v.canal, v.mesa_id, v.caixa_id, v.cliente_id, v.status, v.taxa_entrega, (select e.status from entrega e where e.venda_id = v.id) as status_entrega,
                   coalesce((select sum(t.valor_bruto) from titulo t where t.venda_id = v.id and t.status <> 'CANCELADO'), 0) as recebido
              from venda v where v.id = any(@ids)
            """, new { ids }, ct);
        var itens = await db.ListarAsync<ItemLinha>("""
            select venda_id, id, produto_id, quantidade, quantidade_paga, preco_unitario, cancelado from venda_item where venda_id = any(@ids) order by id
            """, new { ids }, ct);
        foreach (var venda in vendas)
            venda.Itens = [.. itens.Where(i => i.VendaId == venda.Id).Select(i => new ItemVenda
            {
                Id = i.Id, ProdutoId = i.ProdutoId, Quantidade = i.Quantidade, QuantidadePaga = i.QuantidadePaga, PrecoUnitario = i.PrecoUnitario, Cancelado = i.Cancelado
            })];
        return vendas.ToDictionary(v => v.Id);
    }

    public async Task<(bool Existe, long? VendaId)> SituacaoMesaAsync(long mesaId, CancellationToken ct)
    {
        var mesa = await db.ObterAsync<long?>("select id from mesa where id = @mesaId and ativo for update", new { mesaId }, ct);
        return mesa is null ? (false, null) : (true, await db.ObterAsync<long?>("select id from venda where mesa_id = @mesaId and status = 'ABERTA'", new { mesaId }, ct));
    }

    public Task<long> AbrirAsync(long mesaId, long caixaId, int numeroPax, long? clienteId, CancellationToken ct) => db.ValorAsync<long>("""
        insert into venda (mesa_id, caixa_id, numero_pax, cliente_id, usuario_id) values (@mesaId, @caixaId, @numeroPax, @clienteId, @usuarioId) returning id
        """, new { mesaId, caixaId, numeroPax, clienteId, usuarioId = usuario.Id }, ct);

    public Task<long> AbrirEntregaAsync(long caixaId, decimal taxa, long clienteId, CancellationToken ct) => db.ValorAsync<long>("""
        insert into venda (canal, caixa_id, numero_pax, taxa_entrega, cliente_id, usuario_id) values ('ENTREGA', @caixaId, 0, @taxa, @clienteId, @usuarioId) returning id
        """, new { caixaId, taxa, clienteId, usuarioId = usuario.Id }, ct);

    public async Task<long> InserirItemAsync(long vendaId, long produtoId, decimal quantidade, decimal preco, string? observacao, IReadOnlyList<Escolha> escolhas, CancellationToken ct)
    {
        var id = await db.ValorAsync<long>("""
            insert into venda_item (venda_id, produto_id, quantidade, preco_unitario, observacao, usuario_id)
            values (@vendaId, @produtoId, @quantidade, @preco, @observacao, @usuarioId) returning id
            """, new { vendaId, produtoId, quantidade, preco, observacao = Sql.Nulo(observacao), usuarioId = usuario.Id }, ct);
        foreach (var e in escolhas)
            await db.ExecutarAsync("insert into venda_item_escolha (venda_item_id, produto_id, quantidade) values (@id, @ProdutoId, @Quantidade)", new { id, e.ProdutoId, e.Quantidade }, ct);
        // Consumo novo depois do pedido de conta: a mesa volta a "ocupada".
        await db.ExecutarAsync("update venda set conta_solicitada_em = null where id = @vendaId and conta_solicitada_em is not null", new { vendaId }, ct);
        return id;
    }

    public Task GravarCustoAsync(long itemId, decimal custoUnitario, CancellationToken ct) =>
        db.ExecutarAsync("update venda_item set custo_unitario = @custoUnitario where id = @itemId", new { itemId, custoUnitario }, ct);

    public Task<decimal> CustoUnitarioAsync(long itemId, CancellationToken ct) => db.ValorAsync<decimal>("select custo_unitario from venda_item where id = @itemId", new { itemId }, ct);

    public async Task<IReadOnlyList<Escolha>> EscolhasAsync(long itemId, CancellationToken ct) =>
        [.. (await db.ListarAsync<(long Id, decimal Qtde)>("select produto_id, quantidade from venda_item_escolha where venda_item_id = @itemId order by produto_id", new { itemId }, ct))
            .Select(x => new Escolha(x.Id, x.Qtde))];

    public Task AlterarQuantidadeAsync(long itemId, decimal quantidade, CancellationToken ct) =>
        db.ExecutarAsync("update venda_item set quantidade = @quantidade where id = @itemId", new { itemId, quantidade }, ct);

    public Task CancelarItemAsync(long itemId, CancellationToken ct) => db.ExecutarAsync("update venda_item set cancelado = true where id = @itemId", new { itemId }, ct);

    public Task MoverItemAsync(long itemId, long vendaDestinoId, CancellationToken ct) =>
        db.ExecutarAsync("update venda_item set venda_id = @vendaDestinoId where id = @itemId", new { itemId, vendaDestinoId }, ct);

    public Task MudarMesaAsync(long vendaId, long mesaId, CancellationToken ct) => db.ExecutarAsync("update venda set mesa_id = @mesaId where id = @vendaId", new { vendaId, mesaId }, ct);

    public Task IdentificarClienteAsync(long vendaId, long? clienteId, CancellationToken ct) =>
        db.ExecutarAsync("update venda set cliente_id = @clienteId where id = @vendaId", new { vendaId, clienteId }, ct);

    public Task SolicitarContaAsync(long vendaId, bool solicitada, CancellationToken ct) =>
        db.ExecutarAsync("update venda set conta_solicitada_em = case when @solicitada then now() end where id = @vendaId", new { vendaId, solicitada }, ct);

    public Task MarcarPagoAsync(long itemId, decimal quantidade, CancellationToken ct) =>
        db.ExecutarAsync("update venda_item set quantidade_paga = quantidade_paga + @quantidade where id = @itemId", new { itemId, quantidade }, ct);

    public Task EncerrarAsync(long vendaId, StatusVenda status, decimal total, CancellationToken ct) =>
        db.ExecutarAsync("update venda set status = @status, valor_total = @total, fechada_em = now() where id = @vendaId", new { vendaId, status = status.ToString(), total }, ct);

    private sealed class ItemLinha
    {
        public long VendaId { get; init; }
        public long Id { get; init; }
        public long ProdutoId { get; init; }
        public decimal Quantidade { get; init; }
        public decimal QuantidadePaga { get; init; }
        public decimal PrecoUnitario { get; init; }
        public bool Cancelado { get; init; }
    }
}
