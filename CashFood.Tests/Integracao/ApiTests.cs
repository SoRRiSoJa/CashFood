using System.Net;
using System.Net.Http.Json;
using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Comum;
using CashFood.Application.Cozinha;
using CashFood.Application.Estoque;
using CashFood.Application.Financeiro;
using CashFood.Application.Notas;
using CashFood.Application.Produtos;
using CashFood.Application.Relatorios;
using CashFood.Application.Seguranca;
using CashFood.Application.Vendas;
using CashFood.Domain.Comum;
using CashFood.Tests.Dados;

namespace CashFood.Tests.Integracao;

// Os testes dividem o banco, o caixa e as mesas: a coleção faz as classes rodarem em sequência.
[Collection("api")]
public sealed class ApiTests(ApiFixture api)
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;
    private static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "America/Sao_Paulo"));
    private HttpClient Http => api.Admin;

    // ------------------------------------------------------------ apoio
    private async Task<long> AbrirMesaAsync()
    {
        if (await Http.ObterAsync<CaixaDto?>("caixa/atual") is null) await Http.EnviarAsync<long>(Post, "caixa/abrir", new AbrirCaixa(100));
        var livre = (await Http.ObterAsync<List<MesaMapa>>("salao/mesas")).First(m => m.VendaId is null);
        return await Http.EnviarAsync<long>(Post, $"salao/mesas/{livre.MesaId}/abrir", new AbrirMesa(livre.MesaId, 2));
    }

    private async Task<ProdutoResumo> ProdutoAsync(string nome) => (await Http.ObterAsync<Pagina<ProdutoResumo>>($"produtos?busca={Uri.EscapeDataString(nome)}")).Itens[0];
    private async Task<decimal> SaldoAsync(long id) => (await Http.ObterAsync<ProdutoDados>($"produtos/{id}")).EstoqueAtual;
    private Task LancarAsync(long venda, long produto, decimal quantidade, Guid? chave = null) =>
        Http.EnviarAsync<Nada>(Post, $"salao/vendas/{venda}/itens", new RegistrarConsumo(venda, [new ItemConsumo(produto, null, quantidade)], chave));
    private Task<VendaDto> VendaAsync(long id) => Http.ObterAsync<VendaDto>($"salao/vendas/{id}");
    private async Task<long> DinheiroAsync() => (await Http.ObterAsync<List<MeioPagamentoDto>>("meios-pagamento")).First(m => m.Tipo == TipoMeioPagamento.DINHEIRO).Id;
    private async Task QuitarAsync(long venda) => await Http.EnviarAsync<PagamentoRealizado>(Post, $"salao/vendas/{venda}/pagamentos", new RegistrarPagamento(venda, await DinheiroAsync()));

    private async Task<long> NovoProdutoAsync(TipoProduto tipo, UnidadeMedida un, decimal preco = 0)
    {
        var grupo = (await Http.ObterAsync<List<GrupoDto>>("grupos"))[0].Id;
        return await Http.EnviarAsync<long>(Post, "produtos", new ProdutoDados { Descricao = $"Teste {Guid.NewGuid():N}"[..20], Tipo = tipo, UnidadeMedida = un, GrupoId = grupo, PrecoVenda = preco });
    }

    // ------------------------------------------------------------ segurança
    [Fact]
    public async Task Sem_token_nada_e_acessivel()
    {
        using var anonimo = api.Anonimo();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.ChamarAsync(Get, "produtos")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.ChamarAsync(Post, "auth/login", new Entrar("admin", "errada"))).StatusCode);
    }

    [Fact]
    public async Task Atendente_fica_restrito_ao_salao()
    {
        using var atendente = await api.CriarUsuarioAsync(NivelAcesso.ATENDENTE);
        Assert.Equal(HttpStatusCode.OK, (await atendente.ChamarAsync(Get, "salao/mesas")).StatusCode);
        foreach (var caminho in (string[])["relatorios/painel", "fornecedores", "titulos?tipo=PAGAR", "notas", "usuarios", "fichas-tecnicas"])
            Assert.Equal(HttpStatusCode.Forbidden, (await atendente.ChamarAsync(Get, caminho)).StatusCode);
    }

    [Fact]
    public async Task Atendente_quita_a_receber_mas_nao_a_pagar()
    {
        using var atendente = await api.CriarUsuarioAsync(NivelAcesso.ATENDENTE);
        var hoje = Hoje;
        foreach (var (tipo, permitido) in new[] { (TipoTitulo.RECEBER, true), (TipoTitulo.PAGAR, false) })
        {
            var nome = $"T{Guid.NewGuid():N}"[..14];
            await Http.EnviarAsync<int>(Post, "titulos", new LancarTitulo(tipo, await DinheiroAsync(), nome, "Teste", null, hoje, 30, 0, 0));
            var t = (await Http.ObterAsync<ListaTitulos>($"titulos?tipo={tipo}&busca={nome}")).Pagina.Itens[0];
            var r = await atendente.ChamarAsync(Post, $"titulos/{t.Id}/quitar", new QuitarTitulo(t.Id, hoje, 30, 0, 0, null));
            Assert.Equal(permitido, r.IsSuccessStatusCode);
        }
    }

    [Fact]
    public async Task Usuario_inativado_perde_o_acesso_com_token_ainda_valido()
    {
        using var gerente = await api.CriarUsuarioAsync(NivelAcesso.GERENTE);
        await gerente.ObterAsync<Painel>("relatorios/painel");
        var u = (await Http.ObterAsync<List<UsuarioDto>>("usuarios")).MaxBy(x => x.Id)!;
        await Http.EnviarAsync<long>(Put, $"usuarios/{u.Id}", new SalvarUsuario(u.Id, u.Login, null, u.Nivel, null, Ativo: false));
        Assert.Equal(HttpStatusCode.Unauthorized, (await gerente.ChamarAsync(Get, "relatorios/painel")).StatusCode);
    }

    // ------------------------------------------------------------ salão e estoque
    [Fact]
    public async Task Vender_prato_baixa_o_pre_preparo_e_cancelar_devolve()
    {
        var prato = (await Http.ObterAsync<List<FichaResumo>>("fichas-tecnicas?tipo=FICHA_TECNICA")).First(f => f.Produto.StartsWith("Estrogonofe", StringComparison.Ordinal));
        var ficha = await Http.ObterAsync<FichaDto>($"fichas-tecnicas/{prato.ProdutoId}");
        var basePronta = ficha.Itens.First(i => i.Tipo == TipoProduto.PRE_PREPARO);
        var antes = await SaldoAsync(basePronta.ProdutoId);

        var venda = await AbrirMesaAsync();
        await LancarAsync(venda, prato.ProdutoId, 2);
        Assert.Equal(antes - 2 * basePronta.Quantidade * basePronta.FatorCorrecao / ficha.Rendimento, await SaldoAsync(basePronta.ProdutoId));

        // Mudar a ficha entre a venda e o cancelamento não altera o que volta ao estoque.
        await Http.EnviarAsync<long>(Put, $"fichas-tecnicas/{prato.ProdutoId}", new SalvarFicha(prato.ProdutoId, ficha.Rendimento, ficha.Porcoes, ficha.TempoPreparo, ficha.ModoPreparo,
            [.. ficha.Itens.Select(i => new FichaItemEntrada(i.ProdutoId, i.Quantidade * 2, i.UnidadeMedida, i.FatorCorrecao))]));
        var item = (await VendaAsync(venda)).Itens[0];
        await Http.EnviarAsync<Nada>(Delete, $"salao/vendas/{venda}/itens/{item.Id}");
        Assert.Equal(antes, await SaldoAsync(basePronta.ProdutoId));
        await Http.EnviarAsync<Nada>(Post, $"salao/vendas/{venda}/fechar");
    }

    [Fact]
    public async Task Saldo_inicial_do_cadastro_entra_no_estoque_com_movimento()
    {
        var grupo = (await Http.ObterAsync<List<GrupoDto>>("grupos"))[0].Id;
        ProdutoDados Dados(TipoProduto tipo) => new() { Descricao = $"Saldo {Guid.NewGuid():N}", Tipo = tipo, UnidadeMedida = UnidadeMedida.UN, GrupoId = grupo, PrecoCusto = 1.2m, EstoqueAtual = 50 };

        var id = await Http.EnviarAsync<long>(Post, "produtos", Dados(TipoProduto.INSUMO));
        Assert.Equal(50, await SaldoAsync(id));
        var movimento = Assert.Single((await Http.ObterAsync<Pagina<MovimentoDto>>($"estoque/movimentos?produtoId={id}")).Itens);
        Assert.Equal((OrigemMovimento.AJUSTE, 50m, "Saldo inicial"), (movimento.Origem, movimento.SaldoApos, movimento.Motivo));

        // Ficha técnica não tem saldo próprio: recusa, em vez de ignorar o valor.
        Assert.False((await Http.ChamarAsync(Post, "produtos", Dados(TipoProduto.FICHA_TECNICA))).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Ultima_unidade_disputada_por_dois_lancamentos_vende_uma_vez()
    {
        var id = await NovoProdutoAsync(TipoProduto.MERCADORIA, UnidadeMedida.UN, 5);
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(id, 1, "Inventário"));
        var venda = await AbrirMesaAsync();
        var respostas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Http.ChamarAsync(Post, $"salao/vendas/{venda}/itens", new RegistrarConsumo(venda, [new ItemConsumo(id, null, 1)], Guid.NewGuid()))));
        Assert.Single(respostas, r => r.IsSuccessStatusCode);
        Assert.Equal(0, await SaldoAsync(id));
        await QuitarAsync(venda);
    }

    [Fact]
    public async Task Reenvio_com_a_mesma_chave_nao_lanca_duas_vezes()
    {
        var agua = await ProdutoAsync("Água mineral");
        var venda = await AbrirMesaAsync();
        var chave = Guid.NewGuid();
        await LancarAsync(venda, agua.Id, 1, chave);
        await Http.ChamarAsync(Post, $"salao/vendas/{venda}/itens", new RegistrarConsumo(venda, [new ItemConsumo(agua.Id, null, 1)], chave));
        Assert.Equal(1, (await VendaAsync(venda)).Itens.Sum(i => i.Quantidade));
        await QuitarAsync(venda);
    }

    [Fact]
    public async Task Pagamento_parcial_avulso_e_total_fecham_a_mesa()
    {
        var agua = await ProdutoAsync("Água mineral");
        var venda = await AbrirMesaAsync();
        await LancarAsync(venda, agua.Id, 4);
        var item = (await VendaAsync(venda)).Itens[0];
        var meio = await DinheiroAsync();
        var total = 4 * agua.PrecoVenda;

        var parcial = await Http.EnviarAsync<PagamentoRealizado>(Post, $"salao/vendas/{venda}/pagamentos", new RegistrarPagamento(venda, meio, Itens: [new ItemPago(item.Id, 1)], ValorEntregue: 50));
        Assert.Equal((agua.PrecoVenda, 50 - agua.PrecoVenda, false), (parcial.ValorPago, parcial.Troco, parcial.MesaFechada));
        // Unidade paga não pode ser cancelada nem paga de novo além do que resta.
        await Http.FalharAsync(Delete, $"salao/vendas/{venda}/itens/{item.Id}");
        await Http.FalharAsync(Post, $"salao/vendas/{venda}/pagamentos", new RegistrarPagamento(venda, meio, Itens: [new ItemPago(item.Id, 4)]));
        await Http.FalharAsync(Post, $"salao/vendas/{venda}/fechar");

        await Http.EnviarAsync<PagamentoRealizado>(Post, $"salao/vendas/{venda}/pagamentos", new RegistrarPagamento(venda, meio, Valor: 2));
        await Http.FalharAsync(Post, $"salao/vendas/{venda}/pagamentos", new RegistrarPagamento(venda, meio, Valor: total));
        var fim = await Http.EnviarAsync<PagamentoRealizado>(Post, $"salao/vendas/{venda}/pagamentos", new RegistrarPagamento(venda, meio));
        Assert.Equal((total - agua.PrecoVenda - 2, true), (fim.ValorPago, fim.MesaFechada));
    }

    [Fact]
    public async Task Combo_exige_uma_escolha_por_etapa()
    {
        var combo = await Http.ObterAsync<ComboDto>($"combos/{(await Http.ObterAsync<Pagina<ProdutoResumo>>("produtos?tipos=COMBO")).Itens[0].Id}");
        var escolhas = combo.Itens.GroupBy(i => i.Etapa).Select(g => g.Last()).ToList();
        var venda = await AbrirMesaAsync();
        var url = $"salao/vendas/{venda}/itens";
        await Http.FalharAsync(Post, url, new RegistrarConsumo(venda, [new ItemConsumo(combo.ProdutoId, null, 1, null, [escolhas[0].ProdutoId])]));
        await Http.EnviarAsync<Nada>(Post, url, new RegistrarConsumo(venda, [new ItemConsumo(combo.ProdutoId, null, 1, null, [.. escolhas.Select(e => e.ProdutoId)])]));
        Assert.Equal(combo.PrecoVenda + escolhas.Sum(e => e.ValorAdicional), (await VendaAsync(venda)).Total);
        await QuitarAsync(venda);
    }

    // ------------------------------------------------------------ cozinha
    [Fact]
    public async Task Producao_baixa_insumos_e_apura_o_custo_pelo_rendimento_real()
    {
        var insumo = await NovoProdutoAsync(TipoProduto.INSUMO, UnidadeMedida.KG);
        await ComprarAsync(insumo, 10, 30);
        var preparo = await NovoProdutoAsync(TipoProduto.PRE_PREPARO, UnidadeMedida.G);
        await Http.EnviarAsync<long>(Put, $"fichas-tecnicas/{preparo}", new SalvarFicha(preparo, 1000, null, null, null, [new FichaItemEntrada(insumo, 1000, UnidadeMedida.G, 1.5m)]));

        // Planejou 2 kg (consome 3 kg brutos, R$ 90), rendeu 1,8 kg.
        await Http.EnviarAsync<long>(Post, "producoes", new RegistrarProducao(preparo, 2000, 1800, Hoje, null, null));
        Assert.Equal(7, await SaldoAsync(insumo));
        var p = await Http.ObterAsync<ProdutoDados>($"produtos/{preparo}");
        Assert.Equal((1800m, 0.05m), (p.EstoqueAtual, p.PrecoCusto));
    }

    [Fact]
    public async Task Compra_mais_cara_recalcula_o_custo_dos_pratos_pelo_outbox()
    {
        var insumo = await NovoProdutoAsync(TipoProduto.INSUMO, UnidadeMedida.KG);
        await ComprarAsync(insumo, 1, 10);
        var prato = await NovoProdutoAsync(TipoProduto.FICHA_TECNICA, UnidadeMedida.UN, 50);
        await Http.EnviarAsync<long>(Put, $"fichas-tecnicas/{prato}", new SalvarFicha(prato, 1, null, null, null, [new FichaItemEntrada(insumo, 500, UnidadeMedida.G)]));
        Assert.Equal(5, (await Http.ObterAsync<ProdutoDados>($"produtos/{prato}")).PrecoCusto);

        await ComprarAsync(insumo, 1, 30); // média: 20/kg
        for (var i = 0; i < 60 && (await Http.ObterAsync<ProdutoDados>($"produtos/{prato}")).PrecoCusto != 10; i++) await Task.Delay(250);
        Assert.Equal(10, (await Http.ObterAsync<ProdutoDados>($"produtos/{prato}")).PrecoCusto);
    }

    [Fact]
    public async Task Ficha_ciclica_e_recusada()
    {
        var (a, b) = (await NovoProdutoAsync(TipoProduto.PRE_PREPARO, UnidadeMedida.KG), await NovoProdutoAsync(TipoProduto.PRE_PREPARO, UnidadeMedida.KG));
        await Http.ChamarAsync(Put, $"fichas-tecnicas/{a}", new SalvarFicha(a, 1, null, null, null, [new FichaItemEntrada(b, 1, UnidadeMedida.KG)]));
        Assert.EndsWith("ficha_ciclica", await Http.FalharAsync(Put, $"fichas-tecnicas/{b}", new SalvarFicha(b, 1, null, null, null, [new FichaItemEntrada(a, 1, UnidadeMedida.KG)])));
    }

    // ------------------------------------------------------------ NF-e
    private async Task<(Guid Id, PreviaImportacao Previa)> ImportarAsync(string xml)
    {
        using var r = await Http.EnviarXmlAsync(xml);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var id = await r.Content.ReadFromJsonAsync<Guid>();
        return (id, await Http.ObterAsync<PreviaImportacao>($"notas/importacoes/{id}"));
    }

    private async Task ComprarAsync(long produto, decimal quantidade, decimal preco)
    {
        var (id, previa) = await ImportarAsync(NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("X", "Item", "KG", quantidade, preco)).Xml);
        await ConfirmarAsync(id, previa, new VinculoItem(1, produto, null, 1, quantidade));
    }

    private async Task<long> ConfirmarAsync(Guid id, PreviaImportacao previa, params VinculoItem[] itens) => await Http.EnviarAsync<long>(Post, $"notas/importacoes/{id}/confirmar",
        new ConfirmarImportacao(id, Hoje, await DinheiroAsync(), previa.Nota.Duplicatas, null, itens));

    [Fact]
    public async Task Nfe_da_entrada_cria_fornecedor_e_titulo_e_ensina_o_vinculo()
    {
        var cnpj = NfeExemplo.Cnpj();
        ItemExemplo[] itens = [new("REF", "REFRIGERANTE CX12", "CX", 5, 36, Ipi: 3, St: 6, Frete: 20, Desconto: 5), new("ARZ", "ARROZ 5KG", "FD", 2, 150)];
        var (_, xml) = NfeExemplo.Gerar(cnpj, itens);
        var (id, previa) = await ImportarAsync(xml);
        Assert.Null(previa.FornecedorId);
        Assert.All(previa.Itens, i => Assert.Null(i.ProdutoId));
        Assert.Equal(id, (await ImportarAsync(xml)).Id); // reenviar a pendente devolve a mesma

        var refri = await NovoProdutoAsync(TipoProduto.MERCADORIA, UnidadeMedida.UN, 7);
        var grupo = (await Http.ObterAsync<List<GrupoDto>>("grupos"))[0].Id;
        var nota = await Http.ObterAsync<NotaDto>($"notas/{await ConfirmarAsync(id, previa,
            new VinculoItem(1, refri, null, 12, 4), new VinculoItem(2, null, new NovoProduto(null, TipoProduto.INSUMO, UnidadeMedida.KG, grupo), 30, 2))}");

        var p = await Http.ObterAsync<ProdutoDados>($"produtos/{refri}");
        Assert.Equal((48m, 3.4m), (p.EstoqueAtual, p.PrecoCusto)); // recebeu 4 das 5 caixas; custo sobre o faturado
        Assert.Equal(60, await SaldoAsync(nota.Itens[1].ProdutoId));
        Assert.Equal(504, nota.Nota.ValorTotalNota);
        Assert.Equal(504, Assert.Single(nota.Titulos).ValorBruto);

        using (var repetida = await Http.EnviarXmlAsync(xml)) Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);

        var (_, segunda) = await ImportarAsync(NfeExemplo.Gerar(cnpj, itens).Xml);
        Assert.NotNull(segunda.FornecedorId);
        Assert.Equal([(refri, 12m, FormaVinculo.HISTORICO), (nota.Itens[1].ProdutoId, 30m, FormaVinculo.HISTORICO)], segunda.Itens.Select(i => (i.ProdutoId!.Value, i.QtdeEmbalagem, i.Vinculo)));
    }

    [Fact]
    public async Task Confirmacoes_simultaneas_dao_uma_entrada_so()
    {
        var produto = await NovoProdutoAsync(TipoProduto.INSUMO, UnidadeMedida.KG);
        var (id, previa) = await ImportarAsync(NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("X", "Item", "KG", 10, 5)).Xml);
        var comando = new ConfirmarImportacao(id, Hoje, await DinheiroAsync(), previa.Nota.Duplicatas, null, [new VinculoItem(1, produto, null, 1, 10)]);
        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Http.ChamarAsync(Post, $"notas/importacoes/{id}/confirmar", comando)));
        Assert.Single(respostas, r => r.IsSuccessStatusCode);
        Assert.Equal(10, await SaldoAsync(produto));
    }

    // ------------------------------------------------------------ invariantes e relatórios
    [Fact]
    public async Task Relatorios_respondem_e_conferem_entre_si()
    {
        var (de, ate) = (DateTime.UtcNow.AddDays(-30).ToString("yyyy-MM-dd"), DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd"));
        var dias = await Http.ObterAsync<List<FaturamentoDia>>($"relatorios/faturamento?de={de}&ate={ate}");
        var ranking = await Http.ObterAsync<List<RankingProduto>>($"relatorios/ranking?de={de}&ate={ate}&ordem=FATURAMENTO&limite=200");
        Assert.True(dias.Sum(d => d.Faturamento) > 0);
        // A taxa de entrega é faturamento, mas não é produto.
        Assert.Equal(dias.Sum(d => d.Faturamento - d.TaxasEntrega), ranking.Sum(r => r.Faturamento));
        Assert.NotEmpty(await Http.ObterAsync<List<RegiaoClientes>>($"relatorios/mapa-clientes?de={de}&ate={ate}"));
        Assert.NotEmpty((await Http.ObterAsync<FluxoCaixa>($"relatorios/fluxo-caixa?de={de}&ate={ate}")).Dias);
    }

    private Task<Painel> PainelAsync(PeriodoPainel periodo = PeriodoPainel.HOJE) => Http.ObterAsync<Painel>($"relatorios/painel?periodo={periodo}");

    [Fact]
    public async Task Painel_acompanha_venda_cancelamento_e_perda()
    {
        var produto = await NovoProdutoAsync(TipoProduto.MERCADORIA, UnidadeMedida.UN, 12);
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(produto, 20, "Contagem"));
        var antes = await PainelAsync();

        var venda = await AbrirMesaAsync();
        await LancarAsync(venda, produto, 3);
        await LancarAsync(venda, produto, 1);
        await Http.EnviarAsync<Nada>(Delete, $"salao/vendas/{venda}/itens/{(await VendaAsync(venda)).Itens[1].Id}");
        var aberta = await PainelAsync();
        Assert.Equal((antes.Salao.MesasOcupadas + 1, antes.Salao.EmAberto + 36, antes.Vendas.Faturamento), (aberta.Salao.MesasOcupadas, aberta.Salao.EmAberto, aberta.Vendas.Faturamento));

        await QuitarAsync(venda);
        var depois = await PainelAsync();
        Assert.Equal((36m, 1m, 2m, 12m, 1m), (depois.Vendas.Faturamento - antes.Vendas.Faturamento, depois.Vendas.Vendas - antes.Vendas.Vendas, depois.Vendas.Pessoas - antes.Vendas.Pessoas,
            depois.Vendas.Cancelado - antes.Vendas.Cancelado, depois.Vendas.ItensCancelados - antes.Vendas.ItensCancelados));
        Assert.Equal(depois.Vendas.Faturamento, depois.Horas.Sum(h => h.Atual));
        Assert.Equal(depois.Vendas.Faturamento, depois.Pagamentos.Sum(p => p.Total));
        Assert.Equal(depois.Vendas.Faturamento, depois.Dias[^1].Faturamento);

        // Ajuste para cima não é perda; para baixo, é.
        var insumo = (await ProdutoAsync("Tomate")).Id;
        var saldo = await SaldoAsync(insumo);
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(insumo, saldo + 100, "Contagem"));
        Assert.Equal(depois.Estoque.Perdas, (await PainelAsync()).Estoque.Perdas);
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(insumo, saldo, "Estragou"));
        Assert.True((await PainelAsync()).Estoque.Perdas > depois.Estoque.Perdas);
    }

    [Fact]
    public async Task Painel_so_compara_periodos_com_historico_completo()
    {
        // A demonstração tem 28 dias: cobre a semana anterior, mas não as quatro semanas anteriores.
        var semana = await PainelAsync(PeriodoPainel.SETE_DIAS);
        Assert.True(semana.Comparacao!.Faturamento > 0);
        Assert.True(semana.Giro > 0);
        Assert.Equal(semana.Vendas.Faturamento, semana.Dias.TakeLast(7).Sum(d => d.Faturamento));
        Assert.Null((await PainelAsync(PeriodoPainel.QUATRO_SEMANAS)).Comparacao);

        var hoje = await PainelAsync();
        Assert.Equal(7, hoje.Chegadas.Select(c => c.Dia).Distinct().Count());
        Assert.NotEmpty(hoje.Cardapio);
        Assert.Equal(HttpStatusCode.BadRequest, (await Http.ChamarAsync(Get, "relatorios/painel?periodo=99")).StatusCode);
    }

    [Fact]
    public async Task Swagger_desligado_por_padrao_e_saude_publica()
    {
        using var anonimo = api.Anonimo();
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync("/swagger/v1/swagger.json")).StatusCode);
    }
}
