using CashFood.Application.Financeiro;
using CashFood.Application.Notas;

namespace CashFood.Infrastructure.Repositorios;

public sealed class NotaRepository(SessaoDb db, IUsuarioAtual usuario) : INotaRepository
{
    private const string ColunasImportacao = "id, chave_acesso, emitente, numero_nota, valor_total, status, nota_fiscal_id, recebido_em";

    public Task<Pagina<NotaResumo>> ListarAsync(string? busca, DateOnly? de, DateOnly? ate, Paginacao pagina, CancellationToken ct) => db.PaginarAsync<NotaResumo>("""
        n.id, n.origem, n.numero_nota, n.serie, p.nome as fornecedor, n.data_nota, n.data_recebimento, n.valor_total_nota,
        (select count(*)::int from nota_fiscal_item i where i.nota_fiscal_id = n.id) as itens
        """, """
        from nota_fiscal n join pessoa p on p.id = n.fornecedor_id
        where (@busca::text is null or normalizar(p.nome) like normalizar(@busca) or n.numero_nota like @busca or n.chave_acesso like @busca)
          and (@de::date is null or n.data_recebimento >= @de) and (@ate::date is null or n.data_recebimento <= @ate)
        """, "n.data_recebimento desc, n.id desc", new DynamicParameters(new { busca = Sql.Contem(busca), de, ate }), pagina, ct);

    public async Task<NotaDto?> ObterAsync(long id, CancellationToken ct)
    {
        var nota = await db.ObterAsync<NotaCabecalho>("select n.*, p.nome as fornecedor from nota_fiscal n join pessoa p on p.id = n.fornecedor_id where n.id = @id", new { id }, ct);
        if (nota is null) return null;
        var itens = await db.ListarAsync<NotaItemDto>("""
            select i.*, p.descricao as produto, p.unidade_medida as unidade_estoque from nota_fiscal_item i join produto p on p.id = i.produto_id
             where i.nota_fiscal_id = @id order by i.numero_item
            """, new { id }, ct);
        var titulos = await db.ListarAsync<TituloDto>(TituloRepository.Consulta + " where t.nota_fiscal_id = @id order by t.parcela", new { id }, ct);
        return new NotaDto(nota, itens, titulos);
    }

    public Task<bool> ExisteAsync(long fornecedorId, string serie, string numero, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from nota_fiscal where fornecedor_id = @fornecedorId and serie = @serie and numero_nota = @numero)", new { fornecedorId, serie, numero }, ct);

    public async Task<long> InserirAsync(NotaCompleta completa, CancellationToken ct)
    {
        var n = completa.Nota;
        var id = await db.ValorAsync<long>("""
            insert into nota_fiscal (origem, chave_acesso, numero_nota, serie, fornecedor_id, data_pedido, data_nota, data_recebimento, base_calculo_icms, valor_icms,
                                     base_icms_subst, valor_icms_subst, valor_total_ipi, outras_despesas, desconto, valor_total_produtos, valor_total_nota, observacao, usuario_id)
            values (@Origem, @ChaveAcesso, @NumeroNota, @Serie, @FornecedorId, @DataPedido::date, @DataNota, @DataRecebimento, @BaseCalculoIcms, @ValorIcms,
                    @BaseIcmsSubst, @ValorIcmsSubst, @ValorTotalIpi, @OutrasDespesas, @Desconto, @ValorTotalProdutos, @ValorTotalNota, @Observacao, @usuarioId)
            returning id
            """, new
        {
            n.Origem, n.ChaveAcesso, n.NumeroNota, n.Serie, n.FornecedorId, n.DataPedido, n.DataNota, n.DataRecebimento, n.BaseCalculoIcms, n.ValorIcms, n.BaseIcmsSubst,
            n.ValorIcmsSubst, n.ValorTotalIpi, n.OutrasDespesas, n.Desconto, n.ValorTotalProdutos, n.ValorTotalNota, Observacao = Sql.Nulo(n.Observacao), usuarioId = usuario.Id
        }, ct);
        foreach (var i in completa.Itens)
            await db.ExecutarAsync("""
                insert into nota_fiscal_item (nota_fiscal_id, numero_item, produto_id, codigo_fornecedor, descricao_fornecedor, unidade_compra, quantidade_compra,
                                              quantidade_recebida, qtde_embalagem, preco_compra, valor_ipi, valor_icms_subst, outras_despesas, desconto, valor_total, custo_unitario)
                values (@id, @NumeroItem, @ProdutoId, @CodigoFornecedor, @DescricaoFornecedor, @UnidadeCompra, @QuantidadeCompra,
                        @QuantidadeRecebida, @QtdeEmbalagem, @PrecoCompra, @ValorIpi, @ValorIcmsSubst, @OutrasDespesas, @Desconto, @ValorTotal, @CustoUnitario)
                """, new
            {
                id, i.NumeroItem, i.ProdutoId, i.CodigoFornecedor, i.DescricaoFornecedor, i.UnidadeCompra, i.QuantidadeCompra, i.QuantidadeRecebida, i.QtdeEmbalagem,
                i.PrecoCompra, i.ValorIpi, i.ValorIcmsSubst, i.OutrasDespesas, i.Desconto, i.ValorTotal, i.CustoUnitario
            }, ct);
        return id;
    }

    public Task<ImportacaoResumo?> ImportacaoPorChaveAsync(string chave, CancellationToken ct) =>
        db.ObterAsync<ImportacaoResumo>($"select {ColunasImportacao} from nfe_importacao where chave_acesso = @chave", new { chave }, ct);

    public Task<Guid> GuardarXmlAsync(NfeDocumento nfe, string xml, CancellationToken ct) => db.ValorAsync<Guid>("""
        insert into nfe_importacao (id, chave_acesso, emitente, numero_nota, valor_total, xml, usuario_id)
        values (@id, @Chave, @emitente, @Numero, @ValorNota, @xml, @usuarioId)
        on conflict (chave_acesso) do update set chave_acesso = excluded.chave_acesso returning id
        """, new { id = Guid.CreateVersion7(), nfe.Chave, emitente = nfe.Emitente.RazaoSocial, nfe.Numero, nfe.ValorNota, xml, usuarioId = usuario.Id }, ct);

    public async Task<(string Xml, string Status)?> LerXmlAsync(Guid id, bool travar, CancellationToken ct)
    {
        var linhas = await db.ListarAsync<(string, string)>($"select xml, status from nfe_importacao where id = @id{(travar ? " for update" : "")}", new { id }, ct);
        return linhas.Count == 0 ? null : linhas[0];
    }

    public Task<IReadOnlyList<ImportacaoResumo>> PendentesAsync(CancellationToken ct) =>
        db.ListarAsync<ImportacaoResumo>($"select {ColunasImportacao} from nfe_importacao where status = 'PENDENTE' order by recebido_em desc", null, ct);

    public Task MarcarProcessadaAsync(Guid id, long notaId, CancellationToken ct) => db.ExecutarAsync(
        "update nfe_importacao set status = 'PROCESSADA', nota_fiscal_id = @notaId, processado_em = now() where id = @id", new { id, notaId }, ct);

    public async Task<bool> DescartarAsync(Guid id, CancellationToken ct) =>
        await db.ExecutarAsync("delete from nfe_importacao where id = @id and status = 'PENDENTE'", new { id }, ct) == 1;

    public Task<IReadOnlyList<VinculoProduto>> VinculosAsync(long fornecedorId, CancellationToken ct) => db.ListarAsync<VinculoProduto>("""
        select v.codigo_fornecedor, v.unidade_compra, v.produto_id, v.qtde_embalagem from fornecedor_produto v join produto p on p.id = v.produto_id and p.ativo
         where v.fornecedor_id = @fornecedorId
        """, new { fornecedorId }, ct);

    public Task SalvarVinculoAsync(long fornecedorId, VinculoProduto v, CancellationToken ct) => db.ExecutarAsync("""
        insert into fornecedor_produto (fornecedor_id, codigo_fornecedor, unidade_compra, produto_id, qtde_embalagem)
        values (@fornecedorId, @CodigoFornecedor, @UnidadeCompra, @ProdutoId, @QtdeEmbalagem)
        on conflict (fornecedor_id, codigo_fornecedor, unidade_compra)
        do update set produto_id = excluded.produto_id, qtde_embalagem = excluded.qtde_embalagem, atualizado_em = now()
        """, new { fornecedorId, v.CodigoFornecedor, v.UnidadeCompra, v.ProdutoId, v.QtdeEmbalagem }, ct);

    public async Task<IReadOnlyDictionary<string, long>> ProdutosPorGtinAsync(IReadOnlyCollection<string> gtins, CancellationToken ct) =>
        (await db.ListarAsync<(string Gtin, long Id)>("""
            select gtin, min(id) from produto where ativo and gtin = any(@gtins) and tipo in ('INSUMO', 'MERCADORIA', 'PRE_PREPARO') group by gtin
            """, new { gtins = gtins.ToArray() }, ct)).ToDictionary(x => x.Gtin, x => x.Id);
}
