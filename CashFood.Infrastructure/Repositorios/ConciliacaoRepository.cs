using CashFood.Application.Cadastros;
using CashFood.Application.Financeiro;

namespace CashFood.Infrastructure.Repositorios;

public sealed class ConciliacaoRepository(SessaoDb db, IUsuarioAtual usuario) : IConciliacaoRepository
{
    private const string ColunasLinha = "id, conta_corrente_id, data, valor, descricao, fitid, status";
    private const string ConsultaTitulo = """
        select t.id as titulo_id, t.tipo, t.favorecido, t.descricao || case when t.total_parcelas > 1 then ' (' || t.parcela || '/' || t.total_parcelas || ')' else '' end as descricao,
               m.id as meio_id, m.tipo as meio, m.descricao as meio_pagamento, t.data_emissao, coalesce(t.data_pagamento, t.data_vencimento) as data_prevista,
               coalesce(t.valor_pago, t.valor_bruto + t.encargos + t.acrescimo - t.desconto) - t.taxa_cartao as liquido, t.status, x.lancamento_id
          from titulo t join meio_pagamento m on m.id = t.meio_pagamento_id left join extrato_titulo x on x.titulo_id = t.id
        """;

    public async Task<ContaCorrenteDto?> TravarContaAsync(long id, CancellationToken ct) =>
        await db.ObterAsync<ContaCorrenteDto>("select id, descricao, conta, conta_caixa, ativo from conta_corrente where id = @id for update", new { id }, ct);

    public Task<IReadOnlyList<ExtratoLancamento>> LancamentosAsync(long contaId, DateOnly de, DateOnly ate, CancellationToken ct) => db.ListarAsync<ExtratoLancamento>(
        $"select {ColunasLinha} from extrato_lancamento where conta_corrente_id = @contaId and data between @de and @ate order by id", new { contaId, de, ate }, ct);

    public Task<long> InserirImportacaoAsync(long contaId, string arquivo, ExtratoLido e, int novos, int repetidos, CancellationToken ct) => db.ValorAsync<long>("""
        insert into extrato_importacao (conta_corrente_id, arquivo, data_inicio, data_fim, saldo, saldo_em, novos, repetidos, usuario_id)
        values (@contaId, @arquivo, @De, @Ate, @Saldo, @SaldoEm::date, @novos, @repetidos, @usuarioId) returning id
        """, new { contaId, arquivo, e.De, e.Ate, e.Saldo, e.SaldoEm, novos, repetidos, usuarioId = usuario.Id }, ct);

    public Task InserirLinhasAsync(long importacaoId, long contaId, IReadOnlyList<ExtratoLinhaLida> linhas, CancellationToken ct) => linhas.Count == 0 ? Task.CompletedTask : db.ExecutarAsync("""
        insert into extrato_lancamento (importacao_id, conta_corrente_id, data, valor, descricao, fitid)
        select @importacaoId, @contaId, l.data, l.valor, l.descricao, l.fitid
          from unnest(@datas::text[]::date[], @valores::numeric[], @descricoes::text[], @fitids::text[]) with ordinality as l (data, valor, descricao, fitid, ordem) order by l.ordem
        """, new
    {
        importacaoId, contaId, datas = linhas.Select(l => l.Data.ToString("yyyy-MM-dd")).ToArray(), valores = linhas.Select(l => l.Valor).ToArray(),
        descricoes = linhas.Select(l => l.Descricao).ToArray(), fitids = linhas.Select(l => l.Fitid).ToArray()
    }, ct);

    public Task<ImportacaoExtrato?> UltimaImportacaoAsync(long contaId, CancellationToken ct) => db.ObterAsync<ImportacaoExtrato>("""
        select i.arquivo, i.data_inicio, i.data_fim, i.saldo, i.saldo_em, i.criado_em,
               case when i.saldo_em is not null then c.saldo_inicial + coalesce((
                   select sum(case t.tipo when 'RECEBER' then t.valor_pago - t.taxa_cartao else -t.valor_pago end)
                     from titulo t where t.conta_corrente_id = c.id and t.status = 'QUITADO' and t.data_pagamento <= i.saldo_em), 0) end as saldo_sistema
          from extrato_importacao i join conta_corrente c on c.id = i.conta_corrente_id
         where i.conta_corrente_id = @contaId order by i.data_fim desc, i.id desc limit 1
        """, new { contaId }, ct);

    public async Task<IReadOnlyDictionary<StatusExtrato, int>> ContagemAsync(long contaId, CancellationToken ct) =>
        (await db.ListarAsync<(string Status, int Total)>("select status, count(*)::int from extrato_lancamento where conta_corrente_id = @contaId group by status", new { contaId }, ct))
            .ToDictionary(x => Enum.Parse<StatusExtrato>(x.Status), x => x.Total);

    public Task<IReadOnlyList<ExtratoLancamento>> PorStatusAsync(long contaId, StatusExtrato status, int limite, CancellationToken ct) => db.ListarAsync<ExtratoLancamento>($"""
        select {ColunasLinha} from extrato_lancamento where conta_corrente_id = @contaId and status = @status
         order by {(status == StatusExtrato.PENDENTE ? "data, id" : "resolvido_em desc, id desc")} limit @limite
        """, new { contaId, status = status.ToString(), limite }, ct);

    public Task<ExtratoLancamento?> LancamentoAsync(long id, bool travar, CancellationToken ct) =>
        db.ObterAsync<ExtratoLancamento>($"select {ColunasLinha} from extrato_lancamento where id = @id{(travar ? " for update" : "")}", new { id }, ct);

    public Task<IReadOnlyList<TituloConciliavel>> CandidatosAsync(long contaId, TipoTitulo? tipo, DateOnly de, DateOnly ate, string? busca, CancellationToken ct) => db.ListarAsync<TituloConciliavel>($"""
        {ConsultaTitulo}
         where t.conta_corrente_id = @contaId and t.status <> 'CANCELADO' and x.titulo_id is null and (@tipo::text is null or t.tipo = @tipo)
           and coalesce(t.data_pagamento, t.data_vencimento) between @de and @ate
           and (@busca::text is null or normalizar(t.favorecido) like normalizar(@busca) or normalizar(t.descricao) like normalizar(@busca))
         order by data_prevista, t.id
        """, new { contaId, tipo = tipo?.ToString(), de, ate, busca = Sql.Contem(busca) }, ct);

    public Task<IReadOnlyList<TituloConciliavel>> TitulosDasLinhasAsync(IReadOnlyCollection<long> lancamentos, CancellationToken ct) =>
        db.ListarAsync<TituloConciliavel>($"{ConsultaTitulo} where x.lancamento_id = any(@ids) order by data_prevista, t.id", new { ids = lancamentos.ToArray() }, ct);

    public Task<IReadOnlyList<VinculoExtrato>> VinculosAsync(long lancamentoId, CancellationToken ct) => db.ListarAsync<VinculoExtrato>(
        "select titulo_id, origem, desconto_anterior, acrescimo_anterior from extrato_titulo where lancamento_id = @lancamentoId", new { lancamentoId }, ct);

    public Task<bool> JaConciliadoAsync(IReadOnlyCollection<long> titulos, CancellationToken ct) =>
        db.ValorAsync<bool>("select exists (select 1 from extrato_titulo where titulo_id = any(@ids))", new { ids = titulos.ToArray() }, ct);

    public Task VincularAsync(long lancamentoId, VinculoExtrato v, CancellationToken ct) => db.ExecutarAsync("""
        insert into extrato_titulo (titulo_id, lancamento_id, origem, desconto_anterior, acrescimo_anterior) values (@TituloId, @lancamentoId, @Origem, @DescontoAnterior, @AcrescimoAnterior)
        """, new { lancamentoId, v.TituloId, v.Origem, v.DescontoAnterior, v.AcrescimoAnterior }, ct);

    public Task DesvincularAsync(long lancamentoId, CancellationToken ct) => db.ExecutarAsync("delete from extrato_titulo where lancamento_id = @lancamentoId", new { lancamentoId }, ct);

    public Task AlterarStatusAsync(long lancamentoId, StatusExtrato status, CancellationToken ct) => db.ExecutarAsync("""
        update extrato_lancamento set status = @status, resolvido_em = case when @status <> 'PENDENTE' then now() end, usuario_id = case when @status <> 'PENDENTE' then @usuarioId end where id = @lancamentoId
        """, new { lancamentoId, status = status.ToString(), usuarioId = usuario.Id }, ct);
}
