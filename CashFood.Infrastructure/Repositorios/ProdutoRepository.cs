using CashFood.Application.Produtos;
using CashFood.Domain.Cadastros;
using CashFood.Domain.Cozinha;

namespace CashFood.Infrastructure.Repositorios;

public sealed class ProdutoRepository(SessaoDb db, IUsuarioAtual usuario) : IProdutoRepository
{
    private const string ColunasEntidade = "id, codigo_referencia, descricao, tipo, unidade_medida, preco_custo, preco_venda, estoque_atual, ativo";

    public Task<Pagina<ProdutoResumo>> ListarAsync(FiltroProduto f, Paginacao pagina, CancellationToken ct)
    {
        var p = new DynamicParameters(new
        {
            busca = Sql.Contem(f.Busca), tipos = f.Tipos is { Length: > 0 } t ? t.Select(x => x.ToString()).ToArray() : null, f.GrupoId, f.EstoqueBaixo, f.IncluirInativos
        });
        return db.PaginarAsync<ProdutoResumo>("""
            p.id, p.codigo_referencia, p.descricao, p.tipo, p.unidade_medida, g.descricao as grupo, p.preco_custo, p.preco_venda, p.estoque_atual, p.estoque_minimo, p.ativo,
            exists (select 1 from ficha_tecnica f where f.produto_id = p.id and f.ativo) or exists (select 1 from combo_item c where c.combo_id = p.id) as tem_composicao
            """, """
            from produto p join grupo g on g.id = p.grupo_id
            where (p.ativo or @IncluirInativos)
              and (@busca::text is null or normalizar(p.descricao) like normalizar(@busca) or p.codigo_referencia ilike @busca or p.gtin like @busca)
              and (@tipos::text[] is null or p.tipo = any(@tipos::text[]))
              and (@GrupoId::bigint is null or p.grupo_id = @GrupoId)
              and (not @EstoqueBaixo or p.estoque_atual < p.estoque_minimo)
            """, "p.descricao, p.id", p, pagina, ct);
    }

    public async Task<ProdutoDados?> ObterAsync(long id, CancellationToken ct)
    {
        var produto = await db.ObterAsync<ProdutoDados>("select * from produto where id = @id", new { id }, ct);
        if (produto is not null) produto.Tributacao = await db.ObterAsync<TributacaoDto>("select * from produto_tributacao where produto_id = @id", new { id }, ct) ?? new();
        return produto;
    }

    public Task<Produto?> BuscarAsync(long id, CancellationToken ct) => db.ObterAsync<Produto>($"select {ColunasEntidade} from produto where id = @id", new { id }, ct);

    public Task<bool> CodigoEmUsoAsync(string codigo, long? excetoId, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from produto where codigo_referencia = @codigo and id is distinct from @excetoId)", new { codigo = codigo.Trim(), excetoId }, ct);

    public Task<bool> TemHistoricoAsync(long id, CancellationToken ct) => db.ValorAsync<bool>("""
        select exists (select 1 from movimento_estoque where produto_id = @id) or exists (select 1 from ficha_tecnica where produto_id = @id)
            or exists (select 1 from ficha_tecnica_item where produto_id = @id) or exists (select 1 from combo_item where produto_id = @id or combo_id = @id)
            or exists (select 1 from venda_item where produto_id = @id) or exists (select 1 from produto where id = @id and estoque_atual <> 0)
        """, new { id }, ct);

    public async Task<long> SalvarAsync(ProdutoDados d, CancellationToken ct)
    {
        var p = new
        {
            d.Id, codigo = Sql.Nulo(d.CodigoReferencia), descricao = d.Descricao.Trim(), gtin = Sql.Nulo(d.Gtin), tipo = d.Tipo.ToString(), unidade = d.UnidadeMedida.ToString(),
            d.QtdeEmbalagem, ncm = Sql.Nulo(d.Ncm), d.PrecoCusto, d.PrecoVenda, d.EstoqueMinimo, d.GrupoId
        };
        // Custo de pré-preparo, ficha e combo é calculado; só insumo e mercadoria aceitam valor digitado.
        var id = await db.ValorAsync<long>(d.Id is null
            ? """
              insert into produto (codigo_referencia, descricao, gtin, tipo, unidade_medida, qtde_embalagem, ncm, preco_custo, preco_venda, estoque_minimo, grupo_id)
              values (coalesce(@codigo, 'P' || lpad(nextval('produto_codigo_seq')::text, 5, '0')), @descricao, @gtin, @tipo, @unidade, @QtdeEmbalagem, @ncm,
                      case when @tipo in ('INSUMO', 'MERCADORIA') then @PrecoCusto else 0 end, @PrecoVenda, @EstoqueMinimo, @GrupoId)
              returning id
              """
            : """
              update produto set codigo_referencia = coalesce(@codigo, codigo_referencia), descricao = @descricao, gtin = @gtin, tipo = @tipo, unidade_medida = @unidade,
                     qtde_embalagem = @QtdeEmbalagem, ncm = @ncm, preco_custo = case when @tipo in ('INSUMO', 'MERCADORIA') then @PrecoCusto else preco_custo end,
                     preco_venda = @PrecoVenda, estoque_minimo = @EstoqueMinimo, grupo_id = @GrupoId, atualizado_em = now()
               where id = @Id returning id
              """, p, ct);
        var t = d.Tributacao;
        await db.ExecutarAsync("""
            insert into produto_tributacao (produto_id, percentual_pis, cst_pis, cfop, cst_cofins, percentual_cofins, csosn, aliquota_csosn, cest,
                                            aliquota_icms, aliquota_federal, aliquota_estadual, aliquota_municipal, situacao_tributaria)
            values (@id, @PercentualPis, @cstPis, @cfop, @cstCofins, @PercentualCofins, @csosn, @AliquotaCsosn, @cest,
                    @AliquotaIcms, @AliquotaFederal, @AliquotaEstadual, @AliquotaMunicipal, @situacao)
            on conflict (produto_id) do update set percentual_pis = excluded.percentual_pis, cst_pis = excluded.cst_pis, cfop = excluded.cfop,
                cst_cofins = excluded.cst_cofins, percentual_cofins = excluded.percentual_cofins, csosn = excluded.csosn, aliquota_csosn = excluded.aliquota_csosn,
                cest = excluded.cest, aliquota_icms = excluded.aliquota_icms, aliquota_federal = excluded.aliquota_federal,
                aliquota_estadual = excluded.aliquota_estadual, aliquota_municipal = excluded.aliquota_municipal, situacao_tributaria = excluded.situacao_tributaria
            """, new
        {
            id, t.PercentualPis, cstPis = Sql.Nulo(t.CstPis), cfop = Sql.Nulo(t.Cfop), cstCofins = Sql.Nulo(t.CstCofins), t.PercentualCofins, csosn = Sql.Nulo(t.Csosn),
            t.AliquotaCsosn, cest = Sql.Nulo(t.Cest), t.AliquotaIcms, t.AliquotaFederal, t.AliquotaEstadual, t.AliquotaMunicipal, situacao = t.SituacaoTributaria.ToString()
        }, ct);
        return id;
    }

    public async Task<IReadOnlyDictionary<long, Produto>> TravarAsync(IEnumerable<long> ids, CancellationToken ct) =>
        (await db.ListarAsync<Produto>($"select {ColunasEntidade} from produto where id = any(@ids) order by id for update", new { ids = ids.Distinct().ToArray() }, ct))
        .ToDictionary(p => p.Id);

    public Task GravarSaldoAsync(Produto p, CancellationToken ct) => db.ExecutarAsync(
        "update produto set estoque_atual = @EstoqueAtual, preco_custo = @PrecoCusto, atualizado_em = now() where id = @Id", new { p.Id, p.EstoqueAtual, p.PrecoCusto }, ct);

    public Task AtualizarCustoAsync(long id, decimal custo, CancellationToken ct) =>
        db.ExecutarAsync("update produto set preco_custo = @custo, atualizado_em = now() where id = @id and preco_custo <> @custo", new { id, custo }, ct);

    public Task RegistrarMovimentoAsync(MovimentoEstoque m, CancellationToken ct) => db.ExecutarAsync("""
        insert into movimento_estoque (produto_id, tipo, origem, quantidade, saldo_apos, custo_unitario, motivo, venda_item_id, producao_id, nota_fiscal_id, usuario_id)
        values (@ProdutoId, @tipo, @origem, @Quantidade, @SaldoApos, @CustoUnitario, @Motivo, @VendaItemId, @ProducaoId, @NotaFiscalId, @usuarioId)
        """, new
    {
        m.ProdutoId, tipo = m.Tipo.ToString(), origem = m.Origem.ToString(), m.Quantidade, m.SaldoApos, m.CustoUnitario, m.Motivo, m.VendaItemId, m.ProducaoId, m.NotaFiscalId,
        usuarioId = usuario.Id
    }, ct);

    public async Task<IReadOnlyList<Consumo>> ConsumoDoItemAsync(long vendaItemId, CancellationToken ct) => [.. (await db.ListarAsync<(long Id, decimal Quantidade)>("""
        select produto_id, sum(case tipo when 'SAIDA' then quantidade else -quantidade end) from movimento_estoque
         where venda_item_id = @vendaItemId group by produto_id
        having sum(case tipo when 'SAIDA' then quantidade else -quantidade end) > 0 order by produto_id
        """, new { vendaItemId }, ct)).Select(x => new Consumo(x.Id, x.Quantidade))];

    public Task<Pagina<MovimentoDto>> MovimentosAsync(long? produtoId, OrigemMovimento? origem, DateOnly? de, DateOnly? ate, Paginacao pagina, CancellationToken ct) =>
        db.PaginarAsync<MovimentoDto>("""
            m.id, m.criado_em, m.produto_id, p.descricao as produto, p.unidade_medida as unidade, m.tipo, m.origem, m.quantidade, m.saldo_apos, m.custo_unitario, m.motivo,
            u.login as usuario
            """, """
            from movimento_estoque m join produto p on p.id = m.produto_id join usuario u on u.id = m.usuario_id
            where (@produtoId::bigint is null or m.produto_id = @produtoId) and (@origem::text is null or m.origem = @origem)
              and (@de::date is null or m.criado_em >= @de::date) and (@ate::date is null or m.criado_em < @ate::date + 1)
            """, "m.id desc", new DynamicParameters(new { produtoId, origem = origem?.ToString(), de, ate }), pagina, ct);
}
