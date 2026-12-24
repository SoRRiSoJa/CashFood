using CashFood.Application.Relatorios;

namespace CashFood.Infrastructure.Repositorios;

// As datas são do fuso do estabelecimento: a conexão usa Timezone (ver DependencyInjection).
public sealed class RelatorioRepository(SessaoDb db) : IRelatorioRepository
{
    public Task<IReadOnlyList<RankingProduto>> RankingAsync(DateOnly de, DateOnly ate, OrdemRanking ordem, int limite, CancellationToken ct)
    {
        var coluna = ordem switch
        {
            OrdemRanking.FATURAMENTO => "faturamento desc",
            OrdemRanking.MARGEM => "(sum(round(i.quantidade * i.preco_unitario, 2)) - sum(i.quantidade * i.custo_unitario)) / nullif(sum(round(i.quantidade * i.preco_unitario, 2)), 0) desc nulls last",
            _ => "quantidade desc"
        };
        return db.ListarAsync<RankingProduto>($"""
            select p.id as produto_id, p.descricao as produto, g.descricao as grupo, sum(i.quantidade) as quantidade, count(distinct v.id)::int as vendas,
                   sum(round(i.quantidade * i.preco_unitario, 2)) as faturamento, round(sum(i.quantidade * i.custo_unitario), 2) as custo
              from venda v join venda_item i on i.venda_id = v.id and not i.cancelado join produto p on p.id = i.produto_id join grupo g on g.id = p.grupo_id
             where v.status = 'FECHADA' and v.fechada_em >= @de::date and v.fechada_em < @ate::date + 1
             group by p.id, g.descricao order by {coluna}, p.descricao limit @limite
            """, new { de, ate, limite }, ct);
    }

    public async Task<FluxoCaixa> FluxoAsync(DateOnly de, DateOnly ate, long? contaId, CancellationToken ct)
    {
        var anterior = await db.ValorAsync<decimal>("""
            select coalesce((select sum(saldo_inicial) from conta_corrente where @contaId::bigint is null or id = @contaId), 0)
                 + coalesce((select sum(case tipo when 'RECEBER' then valor_pago - taxa_cartao else -valor_pago end) from titulo
                              where status = 'QUITADO' and data_pagamento < @de and (@contaId::bigint is null or conta_corrente_id = @contaId)), 0)
            """, new { de, contaId }, ct);
        var dias = await db.ListarAsync<FluxoDia>("""
            select d::date as dia,
                   coalesce(sum(t.valor_pago - t.taxa_cartao) filter (where t.tipo = 'RECEBER' and t.status = 'QUITADO'), 0) as entradas,
                   coalesce(sum(t.valor_pago) filter (where t.tipo = 'PAGAR' and t.status = 'QUITADO'), 0) as saidas,
                   coalesce(sum(t.valor_bruto + t.encargos + t.acrescimo - t.desconto - t.taxa_cartao) filter (where t.tipo = 'RECEBER' and t.status = 'ABERTO'), 0) as entradas_previstas,
                   coalesce(sum(t.valor_bruto + t.encargos + t.acrescimo - t.desconto) filter (where t.tipo = 'PAGAR' and t.status = 'ABERTO'), 0) as saidas_previstas
              from generate_series(@de::date, @ate::date, interval '1 day') d
              left join titulo t on case t.status when 'QUITADO' then t.data_pagamento when 'ABERTO' then t.data_vencimento end = d::date
                                and (@contaId::bigint is null or t.conta_corrente_id = @contaId)
             group by d order by d
            """, new { de, ate, contaId }, ct);
        return new FluxoCaixa(anterior, dias);
    }

    public Task<IReadOnlyList<FaturamentoDia>> FaturamentoAsync(DateOnly de, DateOnly ate, CancellationToken ct) => db.ListarAsync<FaturamentoDia>("""
        select d::date as dia, count(v.id)::int as vendas, coalesce(sum(v.numero_pax), 0)::int as pessoas, coalesce(sum(v.valor_total), 0) as faturamento,
               round(coalesce(sum((select sum(i.quantidade * i.custo_unitario) from venda_item i where i.venda_id = v.id and not i.cancelado)), 0), 2) as custo
          from generate_series(@de::date, @ate::date, interval '1 day') d
          left join venda v on v.status = 'FECHADA' and v.fechada_em >= d and v.fechada_em < d + interval '1 day'
         group by d order by d
        """, new { de, ate }, ct);

    public Task<IReadOnlyList<RegiaoClientes>> MapaClientesAsync(DateOnly de, DateOnly ate, CancellationToken ct) => db.ListarAsync<RegiaoClientes>("""
        select coalesce(ci.uf, '') as uf, coalesce(ci.nome, 'Sem cidade') as cidade, coalesce(initcap(p.bairro), 'Sem bairro') as bairro, count(distinct c.pessoa_id)::int as clientes,
               count(v.id)::int as vendas, coalesce(sum(v.valor_total), 0) as faturamento
          from cliente c join pessoa p on p.id = c.pessoa_id left join cidade ci on ci.id = p.cidade_id
          left join venda v on v.cliente_id = c.pessoa_id and v.status = 'FECHADA' and v.fechada_em >= @de::date and v.fechada_em < @ate::date + 1
         where c.ativo group by 1, 2, 3 order by faturamento desc, clientes desc, cidade, bairro
        """, new { de, ate }, ct);

    public async Task<PainelTotais> PainelAsync(DateOnly hoje, CancellationToken ct) => (await db.ObterAsync<PainelTotais>("""
        with hoje as (
            select coalesce(sum(valor_total), 0) as faturamento, count(*)::int as vendas, coalesce(sum(numero_pax), 0)::int as pessoas,
                   coalesce(sum((select sum(i.quantidade * i.custo_unitario) from venda_item i where i.venda_id = v.id and not i.cancelado)), 0) as custo
              from venda v where status = 'FECHADA' and fechada_em >= @hoje::date and fechada_em < @hoje::date + 1
        ), abertas as (
            select count(*)::int as mesas,
                   coalesce(sum((select sum(round(i.quantidade * i.preco_unitario, 2)) from venda_item i where i.venda_id = v.id and not i.cancelado)), 0)
                 - coalesce(sum((select sum(t.valor_bruto) from titulo t where t.venda_id = v.id and t.status <> 'CANCELADO')), 0) as saldo
              from venda v where status = 'ABERTA'
        ), titulos as (
            select coalesce(sum(valor) filter (where tipo = 'PAGAR' and data_vencimento < @hoje), 0) as pagar_vencido,
                   coalesce(sum(valor) filter (where tipo = 'PAGAR' and data_vencimento between @hoje and @hoje::date + 7), 0) as pagar_sete,
                   coalesce(sum(valor) filter (where tipo = 'RECEBER' and data_vencimento <= @hoje::date + 7), 0) as receber_sete
              from (select tipo, data_vencimento, valor_bruto + encargos + acrescimo - desconto as valor from titulo where status = 'ABERTO') t
        )
        select h.faturamento as faturamento_hoje, h.vendas as vendas_hoje, h.pessoas as pessoas_hoje, round(h.custo, 2) as custo_hoje,
               round((select coalesce(sum(valor_total), 0) / 4 from venda
                       where status = 'FECHADA' and fechada_em::date in (@hoje::date - 7, @hoje::date - 14, @hoje::date - 21, @hoje::date - 28)
                         and fechada_em >= @hoje::date - 28), 2) as media_mesmo_dia_semana,
               a.mesas as mesas_ocupadas, (select count(*)::int from mesa where ativo) as mesas_total, a.saldo as em_aberto,
               t.pagar_vencido, t.pagar_sete as pagar_sete_dias, t.receber_sete as receber_sete_dias,
               (select count(*)::int from produto where ativo and estoque_atual < estoque_minimo) as produtos_abaixo_minimo,
               (select count(*)::int from nfe_importacao where status = 'PENDENTE') as notas_pendentes
          from hoje h, abertas a, titulos t
        """, new { hoje }, ct))!;
}
