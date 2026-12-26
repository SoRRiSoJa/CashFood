using CashFood.Application.Relatorios;

namespace CashFood.Infrastructure.Repositorios;

public sealed class IndicadoresEntregaRepository(SessaoDb db) : IIndicadoresEntregaRepository
{
    // Uma linha por entrega concluída no período. O valor vem dos itens: a venda só fecha no acerto.
    private const string Base = """
        with e as (
            select e.*, v.aberta_em, v.taxa_entrega, pe.nome as entregador, e.concluida_em <= e.prometida_para as no_prazo,
                   v.taxa_entrega + (select coalesce(sum(round(i.quantidade * i.preco_unitario, 2)), 0) from venda_item i where i.venda_id = v.id and not i.cancelado) as valor
              from entrega e join venda v on v.id = e.venda_id left join pessoa pe on pe.id = e.entregador_id
             where e.concluida_em >= @de::date and e.concluida_em < @ate::date + 1
        )
        """;

    private const string Indicadores = """
        count(*) filter (where status = 'ENTREGUE')::int as entregues, count(*) filter (where status = 'ENTREGUE' and no_prazo)::int as no_prazo,
        count(*) filter (where status = 'ENTREGUE' and tentativas = 1)::int as de_primeira, count(*) filter (where status = 'NAO_ENTREGUE')::int as nao_entregues,
        count(*) filter (where status = 'CANCELADA')::int as canceladas, count(*) filter (where status = 'ENTREGUE' and com_codigo)::int as com_codigo,
        coalesce(sum(valor) filter (where status = 'ENTREGUE'), 0) as faturamento, coalesce(sum(taxa_entrega) filter (where status = 'ENTREGUE'), 0) as taxas,
        coalesce(sum(repasse) filter (where status = 'ENTREGUE'), 0) as repasses,
        avg(extract(epoch from concluida_em - aberta_em) / 60) filter (where status = 'ENTREGUE') as minutos_total, avg(avaliacao) as nota, count(avaliacao)::int as avaliacoes
        """;

    // Só a parte de cada turno que cai dentro do período; o turno aberto conta até agora.
    private const string Horas = """
        coalesce(sum(extract(epoch from least(coalesce(t.fim, now()), (@ate::date + 1)::timestamptz) - greatest(t.inicio, @de::date::timestamptz)) / 3600), 0)
          from entregador_turno t where t.inicio < @ate::date + 1 and coalesce(t.fim, now()) > @de::date
        """;

    public async Task<RelatorioEntregasDto> RelatorioAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        var p = new { de, ate };
        var resumo = await db.ObterAsync<ResumoEntregas>($"""
            {Base}
            select {Indicadores},
                   avg(extract(epoch from pronta_em - aberta_em) / 60) filter (where status = 'ENTREGUE') as minutos_preparo,
                   avg(extract(epoch from saiu_em - pronta_em) / 60) filter (where status = 'ENTREGUE') as minutos_espera,
                   avg(extract(epoch from concluida_em - saiu_em) / 60) filter (where status = 'ENTREGUE') as minutos_rota,
                   (select coalesce(sum(adicional), 0) from acerto_entrega where criado_em >= @de::date and criado_em < @ate::date + 1) as adicionais,
                   (select {Horas}) as horas_de_turno,
                   coalesce((select sum(valor_total) from venda where status = 'FECHADA' and canal = 'SALAO' and fechada_em >= @de::date and fechada_em < @ate::date + 1), 0)
                     + coalesce(sum(valor) filter (where status = 'ENTREGUE'), 0) as faturamento_da_casa
              from e
            """, p, ct);
        return new RelatorioEntregasDto(resumo!,
            await db.ListarAsync<LinhaEntregas>($"""
                {Base}
                select entregador as nome, {Indicadores}, avg(distancia_km) as distancia_km, (select {Horas} and t.entregador_id = e.entregador_id) as horas_de_turno
                  from e where entregador_id is not null group by entregador_id, entregador order by entregues desc, nome
                """, p, ct),
            await db.ListarAsync<LinhaEntregas>($"""
                {Base}, f as (select e.*, case when distancia_km is null then null else least(floor(distancia_km / 2) * 2, 10) end as faixa from e)
                select case when faixa is null then 'Sem posição no mapa' when faixa >= 10 then '10 km ou mais' else faixa || ' a ' || faixa + 2 || ' km' end as nome, {Indicadores}, avg(distancia_km) as distancia_km
                  from f where status <> 'CANCELADA' group by faixa order by faixa nulls last
                """, p, ct),
            await db.ListarAsync<LinhaEntregas>($"""
                {Base}
                select coalesce(initcap(bairro), 'Sem bairro') as nome, {Indicadores}, avg(distancia_km) as distancia_km
                  from e where status <> 'CANCELADA' group by 1 order by entregues desc, nome limit 15
                """, p, ct),
            await db.ListarAsync<MotivoEntrega>($"""
                {Base} select motivo, count(*)::int as quantidade from e where status in ('NAO_ENTREGUE', 'CANCELADA') and motivo is not null group by motivo order by 2 desc, 1 limit 10
                """, p, ct));
    }

    public async Task<EntregasPainel?> PainelAsync(DateOnly de, DateOnly ate, CancellationToken ct) => !await db.ValorAsync<bool>("select exists (select 1 from entrega)", null, ct)
        ? null
        : await db.ObterAsync<EntregasPainel>($"""
            {Base}
            select {Indicadores}, a.*, (select count(*)::int from entregador_turno where fim is null) as entregadores_em_turno
              from (select count(*) filter (where status = 'PREPARO')::int as na_cozinha, count(*) filter (where status = 'PRONTA')::int as prontas,
                           count(*) filter (where status = 'EM_ROTA')::int as em_rota, count(*) filter (where status = 'NAO_ENTREGUE')::int as voltaram,
                           count(*) filter (where status <> 'NAO_ENTREGUE' and prometida_para < now())::int as atrasadas
                      from entrega where status in ('PREPARO', 'PRONTA', 'EM_ROTA', 'NAO_ENTREGUE')) a left join e on true
             group by a.na_cozinha, a.prontas, a.em_rota, a.voltaram, a.atrasadas
            """, new { de, ate }, ct);
}
