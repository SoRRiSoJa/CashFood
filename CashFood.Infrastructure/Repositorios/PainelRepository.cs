using CashFood.Application.Relatorios;

namespace CashFood.Infrastructure.Repositorios;

// Como nos relatórios, as datas são do fuso do estabelecimento: a conexão usa Timezone.
public sealed class PainelRepository(SessaoDb db) : IPainelRepository
{
    public Task<IReadOnlyList<VendasPainel>> VendasAsync(RecortePainel r, CancellationToken ct) => db.ListarAsync<VendasPainel>("""
        with janela as (
            select n as recuo, (@Inicio::date - n * @Passo)::timestamptz as inicio, now() - make_interval(days => n * @Passo) as fim,
                   (@Inicio::date - n * @Passo + @Dias)::timestamptz as fim_inteiro
              from generate_series(0, @Anteriores) n
        )
        select j.recuo, v.*, c.*,
               -- dois dias de folga: a casa pode não abrir no primeiro dia da janela
               exists (select 1 from venda x where x.status = 'FECHADA' and x.fechada_em < j.inicio + interval '3 days') as coberta
          from janela j
         cross join lateral (
            select coalesce(sum(x.valor_total) filter (where x.ate_agora), 0) as faturamento, coalesce(sum(x.valor_total), 0) as faturamento_inteiro,
                   count(*) filter (where x.ate_agora)::numeric as vendas, coalesce(sum(x.numero_pax) filter (where x.ate_agora), 0)::numeric as pessoas,
                   coalesce(sum(x.custo) filter (where x.ate_agora), 0) as custo,
                   coalesce(sum(extract(epoch from x.fechada_em - x.aberta_em) / 60) filter (where x.ate_agora and not x.entrega), 0) as minutos,
                   count(*) filter (where x.ate_agora and x.entrega)::numeric as entregas, coalesce(sum(x.valor_total) filter (where x.ate_agora and x.entrega), 0) as faturamento_entregas,
                   coalesce(sum(x.taxa_entrega) filter (where x.ate_agora), 0) as taxas_entrega,
                   count(distinct x.fechada_em::date) filter (where x.ate_agora)::numeric as dias, count(distinct x.fechada_em::date)::numeric as dias_inteiro
              from (select v.valor_total, v.taxa_entrega, v.canal = 'ENTREGA' as entrega, v.numero_pax, v.aberta_em, v.fechada_em, v.fechada_em <= j.fim as ate_agora,
                           (select sum(i.quantidade * i.custo_unitario) from venda_item i where i.venda_id = v.id and not i.cancelado) as custo
                      from venda v where v.status = 'FECHADA' and v.fechada_em >= j.inicio and v.fechada_em < j.fim_inteiro) x
         ) v
         cross join lateral (
            select coalesce(sum(round(i.quantidade * i.preco_unitario, 2)), 0) as cancelado, count(*)::numeric as itens_cancelados
              from venda_item i where i.cancelado and i.lancado_em >= j.inicio and i.lancado_em <= j.fim
         ) c
         order by j.recuo
        """, r, ct);

    public Task<IReadOnlyList<HoraPainel>> HorasAsync(RecortePainel r, CancellationToken ct) => db.ListarAsync<HoraPainel>("""
        select extract(hour from fechada_em)::int as hora, coalesce(sum(valor_total) filter (where fechada_em >= @Inicio::date), 0) as atual,
               coalesce(sum(valor_total) filter (where fechada_em < @Inicio::date), 0) as anterior
          from venda
         where status = 'FECHADA' and fechada_em >= @Inicio::date - @Anteriores * @Passo and (@Dias > 1 or (@Hoje::date - fechada_em::date) % 7 = 0)
         group by 1 order by 1
        """, r, ct);

    public Task<IReadOnlyList<ChegadaPainel>> ChegadasAsync(DateOnly hoje, CancellationToken ct) => db.ListarAsync<ChegadaPainel>("""
        with v as (
            select aberta_em::date as data, extract(isodow from aberta_em)::int as dia, extract(hour from aberta_em)::int as hora, numero_pax
              from venda where canal = 'SALAO' and status = 'FECHADA' and fechada_em >= @hoje::date - 28 and fechada_em < @hoje::date
        ), dias as (select dia, count(distinct data) as total from v group by dia)
        select v.dia, v.hora, sum(v.numero_pax)::numeric / d.total as pessoas from v join dias d on d.dia = v.dia group by v.dia, v.hora, d.total order by v.dia, v.hora
        """, new { hoje }, ct);

    public async Task<SalaoPainel> SalaoAsync(CancellationToken ct) => (await db.ObterAsync<SalaoPainel>("""
        select count(v.id)::int as mesas_ocupadas, count(*)::int as mesas_total, coalesce(sum(v.numero_pax), 0)::int as pessoas_sentadas, coalesce(sum(m.capacidade), 0)::int as lugares,
               count(v.conta_solicitada_em)::int as contas_pedidas,
               coalesce(sum((select sum(round(i.quantidade * i.preco_unitario, 2)) from venda_item i where i.venda_id = v.id and not i.cancelado)), 0)
             - coalesce(sum((select sum(t.valor_bruto) from titulo t where t.venda_id = v.id and t.status <> 'CANCELADO')), 0) as em_aberto
          from mesa m left join venda v on v.mesa_id = m.id and v.status = 'ABERTA' where m.ativo
        """, null, ct))!;

    public Task<IReadOnlyList<PagamentoPainel>> PagamentosAsync(DateOnly inicio, CancellationToken ct) => db.ListarAsync<PagamentoPainel>("""
        select m.tipo, sum(t.valor_bruto) as total, sum(t.taxa_cartao) as taxas
          from venda v join titulo t on t.venda_id = v.id and t.status <> 'CANCELADO' join meio_pagamento m on m.id = t.meio_pagamento_id
         where v.status = 'FECHADA' and v.fechada_em >= @inicio::date group by m.tipo order by total desc
        """, new { inicio }, ct);

    public async Task<TurnosPainel> TurnosAsync(DateOnly inicio, CancellationToken ct) => (await db.ObterAsync<TurnosPainel>("""
        select count(*) filter (where fechado_em >= @inicio::date)::int as fechados,
               coalesce(sum(valor_informado - valor_esperado) filter (where fechado_em >= @inicio::date), 0) as diferenca,
               count(*) filter (where status = 'FECHADO')::int as a_conferir
          from caixa where fechado_em >= @inicio::date or status = 'FECHADO'
        """, new { inicio }, ct))!;

    public async Task<ClientesPainel> ClientesAsync(DateOnly inicio, CancellationToken ct) => (await db.ObterAsync<ClientesPainel>("""
        with c as (
            select cliente_id, count(*) as vendas from venda where status = 'FECHADA' and fechada_em >= @inicio::date and cliente_id is not null group by cliente_id
        )
        select coalesce(sum(vendas), 0)::int as vendas_identificadas, count(*)::int as clientes,
               count(*) filter (where (select count(*) from venda v where v.cliente_id = c.cliente_id and v.status = 'FECHADA') >= 2)::int as voltaram
          from c
        """, new { inicio }, ct))!;

    public async Task<CozinhaPainel> CozinhaAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct) => (await db.ObterAsync<CozinhaPainel>("""
        with cardapio as (
            select p.id, p.tipo, p.preco_custo / p.preco_venda * 100 as cmv from produto p
             where p.ativo and p.preco_venda > 0 and p.tipo in ('MERCADORIA', 'FICHA_TECNICA', 'COMBO')
        )
        select s.cmv_alvo, (select count(*)::int from cardapio where tipo <> 'MERCADORIA' and cmv > s.cmv_alvo) as pratos_acima_da_meta,
               (select count(*)::int from cardapio c where not exists (
                   select 1 from venda_item i join venda v on v.id = i.venda_id
                    where i.produto_id = c.id and not i.cancelado and v.status = 'FECHADA' and v.fechada_em >= @hoje::date - 27)) as produtos_sem_venda,
               p.producoes, p.custo_produzido, p.rendimento
          from parametros_sistema s
         cross join (select count(*)::int as producoes, coalesce(sum(custo_total), 0) as custo_produzido, avg(rendimento_real / rendimento_previsto) * 100 as rendimento
                       from producao where data_producao between @inicio and @hoje) p
        """, new { inicio, hoje }, ct))!;

    public async Task<EstoquePainel> EstoqueAsync(DateOnly inicio, DateOnly hoje, CancellationToken ct) => (await db.ObterAsync<EstoquePainel>("""
        with vendido as (
            select sum(case origem when 'ESTORNO' then -quantidade else quantidade end * custo_unitario) as custo, least(@hoje::date - min(criado_em)::date + 1, 28) as dias
              from movimento_estoque where criado_em >= @hoje::date - 27 and origem in ('VENDA', 'ESTORNO')
        )
        select coalesce(sum(p.estoque_atual * p.preco_custo), 0) as valor, count(*) filter (where p.estoque_atual < p.estoque_minimo)::int as abaixo_minimo,
               coalesce((select custo / dias from vendido), 0) as consumo_por_dia,
               (select coalesce(sum(quantidade * custo_unitario), 0) from movimento_estoque where criado_em >= @inicio::date and origem = 'AJUSTE' and tipo = 'SAIDA') as perdas
          from produto p where p.ativo
        """, new { inicio, hoje }, ct))!;

    public Task<IReadOnlyList<ReposicaoPainel>> ReposicaoAsync(DateOnly hoje, int limite, CancellationToken ct) => db.ListarAsync<ReposicaoPainel>("""
        with mov as (
            select produto_id, criado_em, case origem when 'ESTORNO' then -quantidade else quantidade end as quantidade
              from movimento_estoque where criado_em >= @hoje::date - 27 and origem in ('VENDA', 'PRODUCAO', 'ESTORNO') and (tipo = 'SAIDA' or origem = 'ESTORNO')
        ), consumo as (
            select produto_id, sum(quantidade) / (select least(@hoje::date - min(criado_em)::date + 1, 28) from mov) as por_dia from mov group by produto_id
        ), saldo as (
            select p.id as produto_id, p.descricao as produto, p.unidade_medida as unidade, p.estoque_atual as saldo, p.estoque_minimo as minimo,
                   case when c.por_dia > 0 then p.estoque_atual / c.por_dia end as dias_restantes
              from produto p left join consumo c on c.produto_id = p.id
             where p.ativo and p.tipo in ('INSUMO', 'MERCADORIA', 'PRE_PREPARO')
        )
        select * from saldo where saldo < minimo or dias_restantes <= 3 order by dias_restantes nulls last, saldo / nullif(minimo, 0), produto limit @limite
        """, new { hoje, limite }, ct);

    public async Task<FinanceiroPainel> FinanceiroAsync(DateOnly hoje, CancellationToken ct) => (await db.ObterAsync<FinanceiroPainel>("""
        select (select coalesce(sum(s.saldo), 0) from vw_saldo_conta s join conta_corrente c on c.id = s.conta_corrente_id where c.ativo) as saldo,
               coalesce(sum(valor) filter (where tipo = 'PAGAR' and data_vencimento < @hoje), 0) as pagar_vencido,
               coalesce(sum(valor) filter (where tipo = 'PAGAR' and data_vencimento >= @hoje), 0) as pagar_sete_dias,
               coalesce(sum(valor) filter (where tipo = 'RECEBER' and data_vencimento < @hoje), 0) as receber_vencido,
               coalesce(sum(valor) filter (where tipo = 'RECEBER' and data_vencimento >= @hoje), 0) as receber_sete_dias,
               (select count(*)::int from nfe_importacao where status = 'PENDENTE') as notas_pendentes,
               (select count(*)::int from extrato_lancamento where status = 'PENDENTE') as extrato_pendente
          from (select tipo, data_vencimento, valor_bruto + encargos + acrescimo - desconto - taxa_cartao as valor
                  from titulo where status = 'ABERTO' and data_vencimento <= @hoje::date + 7) t
        """, new { hoje }, ct))!;
}
