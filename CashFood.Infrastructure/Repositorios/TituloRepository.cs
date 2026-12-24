using CashFood.Application.Financeiro;
using CashFood.Domain.Financeiro;

namespace CashFood.Infrastructure.Repositorios;

public sealed class TituloRepository(SessaoDb db, IRelogio relogio) : ITituloRepository
{
    private const string Colunas = """
        t.id, t.tipo, t.favorecido, t.descricao, t.observacao, t.data_emissao, t.data_vencimento, t.data_pagamento, t.parcela, t.total_parcelas, t.valor_bruto, t.encargos,
        t.desconto, t.acrescimo, t.taxa_cartao, t.valor_pago, m.descricao as meio_pagamento, c.descricao as conta_corrente, t.venda_id, t.nota_fiscal_id, t.status
        """;
    private const string Origem = "from titulo t join meio_pagamento m on m.id = t.meio_pagamento_id join conta_corrente c on c.id = t.conta_corrente_id";
    internal const string Consulta = $"select {Colunas} {Origem}";

    public async Task<MeioPagamento?> MeioAsync(long id, CancellationToken ct)
    {
        var m = await db.ObterAsync<Application.Cadastros.MeioPagamentoDto>(
            "select id, descricao, tipo, prazo_recebimento, max_parcelas, taxa, conta_corrente_id from meio_pagamento where id = @id and ativo", new { id }, ct);
        return m is null ? null : new MeioPagamento(m.Id, m.Descricao, m.Tipo, m.PrazoRecebimento, m.MaxParcelas, m.Taxa, m.ContaCorrenteId);
    }

    public async Task<ListaTitulos> ListarAsync(FiltroTitulo f, Paginacao pagina, CancellationToken ct)
    {
        const string filtro = """
             where t.tipo = @tipo and (@status::text is null or t.status = @status) and (@ContaCorrenteId::bigint is null or t.conta_corrente_id = @ContaCorrenteId)
               and (@busca::text is null or normalizar(t.favorecido) like normalizar(@busca) or normalizar(t.descricao) like normalizar(@busca)
                    or normalizar(t.observacao) like normalizar(@busca))
               and (@De::date is null or t.data_vencimento >= @De) and (@Ate::date is null or t.data_vencimento <= @Ate)
            """;
        var p = new DynamicParameters(new { tipo = f.Tipo.ToString(), status = f.Status?.ToString(), f.ContaCorrenteId, busca = Sql.Contem(f.Busca), f.De, f.Ate, hoje = relogio.Hoje });
        var totais = await db.ObterAsync<Totais>($"""
            select coalesce(sum(t.valor_bruto + t.encargos + t.acrescimo - t.desconto) filter (where t.status = 'ABERTO'), 0) as aberto,
                   coalesce(sum(t.valor_pago) filter (where t.status = 'QUITADO'), 0) as quitado,
                   coalesce(sum(t.valor_bruto + t.encargos + t.acrescimo - t.desconto) filter (where t.status = 'ABERTO' and t.data_vencimento < @hoje), 0) as vencido
              {Origem}{filtro}
            """, p, ct);
        var lista = await db.PaginarAsync<TituloDto>(Colunas, Origem + filtro, "t.status = 'ABERTO' desc, t.data_vencimento, t.id", p, pagina, ct);
        return new ListaTitulos(lista, totais!.Aberto, totais.Quitado, totais.Vencido);
    }

    public Task<Titulo?> TravarAsync(long id, CancellationToken ct) => db.ObterAsync<Titulo>("select * from titulo where id = @id for update", new { id }, ct);

    public Task<long> InserirAsync(Titulo t, CancellationToken ct) => db.ValorAsync<long>("""
        insert into titulo (tipo, favorecido, descricao, observacao, data_emissao, data_vencimento, data_pagamento, parcela, total_parcelas, valor_bruto, encargos, desconto,
                            acrescimo, taxa_cartao, valor_pago, meio_pagamento_id, conta_corrente_id, caixa_id, venda_id, nota_fiscal_id, status)
        values (@tipo, @Favorecido, @Descricao, @Observacao, @DataEmissao, @DataVencimento, @DataPagamento::date, @Parcela, @TotalParcelas, @ValorBruto, @Encargos, @Desconto,
                @Acrescimo, @TaxaCartao, @ValorPago, @MeioPagamentoId, @ContaCorrenteId, @CaixaId, @VendaId, @NotaFiscalId, @status) returning id
        """, Parametros(t), ct);

    public Task AtualizarAsync(Titulo t, CancellationToken ct) => db.ExecutarAsync("""
        update titulo set observacao = @Observacao, data_pagamento = @DataPagamento::date, desconto = @Desconto, acrescimo = @Acrescimo, valor_pago = @ValorPago, status = @status
         where id = @Id
        """, Parametros(t), ct);

    public Task ExcluirAsync(long id, CancellationToken ct) => db.ExecutarAsync("delete from titulo where id = @id", new { id }, ct);

    private static object Parametros(Titulo t) => new
    {
        t.Id, tipo = t.Tipo.ToString(), t.Favorecido, t.Descricao, t.Observacao, t.DataEmissao, t.DataVencimento, t.DataPagamento, t.Parcela, t.TotalParcelas, t.ValorBruto,
        t.Encargos, t.Desconto, t.Acrescimo, t.TaxaCartao, t.ValorPago, t.MeioPagamentoId, t.ContaCorrenteId, t.CaixaId, t.VendaId, t.NotaFiscalId, status = t.Status.ToString()
    };

    private sealed class Totais { public decimal Aberto { get; init; } public decimal Quitado { get; init; } public decimal Vencido { get; init; } }
}
