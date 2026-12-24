using CashFood.Application.Caixas;

namespace CashFood.Infrastructure.Repositorios;

public sealed class CaixaRepository(SessaoDb db, IUsuarioAtual usuario) : ICaixaRepository
{
    private const string Colunas = "c.id, u.login as usuario, c.aberto_em, c.fechado_em, c.valor_inicial, c.valor_informado, c.valor_esperado, c.status";

    public async Task<CaixaAberto?> AbertoAsync(bool exclusivo, CancellationToken ct)
    {
        var linhas = await db.ListarAsync<(long Id, long Conta)>(
            $"select id, conta_corrente_id from caixa where status = 'ABERTO' for {(exclusivo ? "update" : "share")}", null, ct);
        return linhas.Count == 0 ? null : new CaixaAberto(linhas[0].Id, linhas[0].Conta);
    }

    public Task<long?> IdAbertoAsync(CancellationToken ct) => db.ObterAsync<long?>("select id from caixa where status = 'ABERTO'", null, ct);

    public async Task<(long ContaId, long MeioDinheiroId)?> ContaCaixaAsync(CancellationToken ct)
    {
        var linhas = await db.ListarAsync<(long, long)>("""
            select c.id, m.id from conta_corrente c join meio_pagamento m on m.conta_corrente_id = c.id and m.tipo = 'DINHEIRO' and m.ativo
             where c.conta_caixa and c.ativo order by c.id, m.id limit 1
            """, null, ct);
        return linhas.Count == 0 ? null : linhas[0];
    }

    public Task<long> AbrirAsync(long contaId, decimal valorInicial, CancellationToken ct) => db.ValorAsync<long>(
        "insert into caixa (usuario_id, conta_corrente_id, valor_inicial) values (@usuarioId, @contaId, @valorInicial) returning id",
        new { usuarioId = usuario.Id, contaId, valorInicial }, ct);

    public Task FecharAsync(long id, decimal? informado, decimal esperado, CancellationToken ct) => db.ExecutarAsync("""
        update caixa set status = 'FECHADO', fechado_em = now(), fechado_por = @usuarioId, valor_informado = @informado, valor_esperado = @esperado where id = @id
        """, new { id, informado, esperado, usuarioId = usuario.Id }, ct);

    public async Task<bool> ConciliarAsync(long id, CancellationToken ct) =>
        await db.ExecutarAsync("update caixa set status = 'CONCILIADO' where id = @id and status = 'FECHADO'", new { id }, ct) == 1;

    public Task RegistrarMovimentoAsync(long caixaId, TipoMovimentoCaixa tipo, decimal valor, string observacao, long tituloId, CancellationToken ct) => db.ExecutarAsync("""
        insert into caixa_movimento (caixa_id, tipo, valor, observacao, titulo_id, usuario_id) values (@caixaId, @tipo, @valor, @observacao, @tituloId, @usuarioId)
        """, new { caixaId, tipo = tipo.ToString(), valor, observacao, tituloId, usuarioId = usuario.Id }, ct);

    public async Task<CaixaDto?> ObterAsync(long id, CancellationToken ct)
    {
        var caixa = await db.ObterAsync<CaixaResumo>($"select {Colunas} from caixa c join usuario u on u.id = c.usuario_id where c.id = @id", new { id }, ct);
        if (caixa is null) return null;
        var recebimentos = await db.ListarAsync<TotalMeio>("""
            select m.descricao as meio_pagamento, m.tipo, count(*) filter (where t.parcela = 1)::int as quantidade, sum(t.valor_bruto) as total, sum(t.taxa_cartao) as taxas
              from titulo t join meio_pagamento m on m.id = t.meio_pagamento_id
             where t.caixa_id = @id and t.venda_id is not null and t.status <> 'CANCELADO' group by m.id order by sum(t.valor_bruto) desc
            """, new { id }, ct);
        var movimentos = await db.ListarAsync<MovimentoCaixaDto>("""
            select m.tipo, m.valor, m.observacao, u.login as usuario, m.data from caixa_movimento m join usuario u on u.id = m.usuario_id where m.caixa_id = @id order by m.id
            """, new { id }, ct);
        return new CaixaDto(caixa, recebimentos, movimentos);
    }

    public Task<Pagina<CaixaResumo>> ListarAsync(Paginacao pagina, CancellationToken ct) =>
        db.PaginarAsync<CaixaResumo>(Colunas, "from caixa c join usuario u on u.id = c.usuario_id", "c.id desc", new DynamicParameters(), pagina, ct);
}
