using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Comum;
using CashFood.Application.Entregas;
using CashFood.Application.Estoque;
using CashFood.Application.Financeiro;
using CashFood.Application.Produtos;
using CashFood.Application.Relatorios;
using CashFood.Application.Seguranca;
using CashFood.Application.Vendas;
using CashFood.Domain.Comum;
using CashFood.Domain.Entregas;

namespace CashFood.Tests.Integracao;

[Collection("api")]
public sealed class EntregasTests(ApiFixture api)
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;
    private static readonly Ponto Loja = new(-22.120000m, -51.390000m), Destino = new(-22.135000m, -51.390000m);
    private HttpClient Http => api.Admin;

    // ------------------------------------------------------------ apoio
    private async Task PrepararAsync()
    {
        if (await Http.ObterAsync<CaixaDto?>("caixa/atual") is null) await Http.EnviarAsync<long>(Post, "caixa/abrir", new AbrirCaixa(100));
        await Http.EnviarAsync<Nada>(Put, "entregas/area", new AreaEntrega(Loja.Latitude, Loja.Longitude, [new(3, 5, 40), new(8, 9, 60)]));
    }

    private static string Telefone() => $"18{Random.Shared.NextInt64(900_000_000, 999_999_999)}";

    private static EntregaDados Dados(string? telefone = null, Ponto? ponto = null, decimal? taxa = null, long? meio = null) => new()
    {
        Destinatario = "Cliente de Teste", Telefone = telefone ?? Telefone(), Endereco = "Rua de Teste", Numero = "10", Bairro = "Centro",
        Latitude = (ponto ?? Destino).Latitude, Longitude = (ponto ?? Destino).Longitude, TaxaEntrega = taxa, MeioPagamentoId = meio
    };

    private async Task<long> ProdutoAsync(decimal preco = 20)
    {
        var grupo = (await Http.ObterAsync<List<GrupoDto>>("grupos"))[0].Id;
        var id = await Http.EnviarAsync<long>(Post, "produtos", new ProdutoDados { Descricao = $"Entrega {Guid.NewGuid():N}"[..20], Tipo = TipoProduto.MERCADORIA, UnidadeMedida = UnidadeMedida.UN, GrupoId = grupo, PrecoVenda = preco });
        await Http.EnviarAsync<Nada>(Post, "estoque/ajustes", new AjustarEstoque(id, 50, "Contagem"));
        return id;
    }

    private async Task<long> PedidoAsync(EntregaDados dados, long produto, decimal quantidade = 2)
    {
        var id = await Http.EnviarAsync<long>(Post, "entregas", new CriarEntrega(dados));
        await Http.EnviarAsync<Nada>(Post, $"salao/vendas/{id}/itens", new RegistrarConsumo(id, [new ItemConsumo(produto, null, quantidade)]));
        return id;
    }

    private async Task<(long Id, HttpClient Celular)> EntregadorAsync(decimal valor = 6, bool turno = true)
    {
        var login = $"moto{Guid.NewGuid():N}"[..14];
        var id = await Http.EnviarAsync<long>(Post, "entregadores", new SalvarEntregador(null, "Motoboy de Teste", Telefone(), Veiculo.MOTO, "ABC1D23", valor, login, "senha-do-motoboy"));
        var celular = await api.EntrarAsync(login, "senha-do-motoboy");
        if (turno) await celular.EnviarAsync<Nada>(Post, "entregador/aviso");
        if (turno) await celular.EnviarAsync<Nada>(Post, "entregador/turno");
        return (id, celular);
    }

    private Task SairAsync(long entregador, params long[] pedidos) => Http.EnviarAsync<Nada>(Post, "entregas/saidas", new DespacharEntregas(entregador, pedidos));
    private Task<EntregaDetalhe> DetalheAsync(long id) => Http.ObterAsync<EntregaDetalhe>($"entregas/{id}");
    private Task<VendaDto> VendaAsync(long id) => Http.ObterAsync<VendaDto>($"salao/vendas/{id}");
    private async Task<long> MeioAsync(TipoMeioPagamento tipo) => (await Http.ObterAsync<List<MeioPagamentoDto>>("meios-pagamento")).First(m => m.Tipo == tipo && m.Ativo).Id;
    private async Task<EntregadorMapa> NoMapaAsync(long id) => (await Http.ObterAsync<MapaEntregas>("entregas/mapa")).Entregadores.Single(e => e.Id == id);

    // ------------------------------------------------------------ fluxo
    [Fact]
    public async Task Do_pedido_ao_acerto_estoque_caixa_e_painel_conferem()
    {
        await PrepararAsync();
        var (produto, dinheiro) = (await ProdutoAsync(), await MeioAsync(TipoMeioPagamento.DINHEIRO));
        var antes = await Http.ObterAsync<Painel>("relatorios/painel");
        var pedido = await PedidoAsync(Dados(meio: dinheiro), produto);

        var d = await DetalheAsync(pedido);
        Assert.Equal((StatusEntrega.PREPARO, 1.67m, 45m, 2), (d.Resumo.Status, d.Resumo.DistanciaKm, d.Resumo.Total, d.Resumo.Itens));
        Assert.Equal(40, (d.Resumo.PrometidaPara - d.Resumo.CriadaEm).TotalMinutes, 1);
        Assert.Equal(48, (await Http.ObterAsync<ProdutoDados>($"produtos/{produto}")).EstoqueAtual);

        var (motoboy, celular) = await EntregadorAsync();
        await Http.EnviarAsync<Nada>(Put, $"entregas/{pedido}/pronta", true);
        await SairAsync(motoboy, pedido);
        Assert.EndsWith("pedido_saiu", await Http.FalharAsync(Post, $"salao/vendas/{pedido}/itens", new RegistrarConsumo(pedido, [new ItemConsumo(produto, null, 1)])));

        var tela = await celular.ObterAsync<PainelEntregador>("entregador");
        Assert.Equal(pedido, tela.Entregas.Single().VendaId);
        Assert.EndsWith("codigo_incorreto", await celular.FalharAsync(Post, $"entregador/entregas/{pedido}/entregue", new ConfirmarEntrega(0, d.Codigo == "0000" ? "0001" : "0000")));
        await celular.EnviarAsync<Nada>(Post, $"entregador/entregas/{pedido}/entregue", new ConfirmarEntrega(0, d.Codigo));
        // Entregue, mas o dinheiro ainda está com o entregador.
        Assert.Equal(StatusVenda.ABERTA, (await VendaAsync(pedido)).Venda.Status);

        var pendente = await Http.ObterAsync<AcertoPendente>($"entregadores/{motoboy}/acerto");
        Assert.Equal((45m, 6m), (pendente.Entregas.Single().Saldo, pendente.Entregas.Single().Repasse));
        var chave = Guid.NewGuid();
        var acerto = new FecharAcerto(motoboy, [pedido], [new PagamentoAcerto(pedido, dinheiro)], Adicional: 4, ChaveIdempotencia: chave);
        var caixaAntes = (await Http.ObterAsync<CaixaDto>("caixa/atual")).DinheiroEsperado;
        Assert.Equal(new AcertoFeito(1, 45, 10), await Http.EnviarAsync<AcertoFeito>(Post, $"entregadores/{motoboy}/acerto", acerto));
        Assert.Equal(caixaAntes + 45 - 10, (await Http.ObterAsync<CaixaDto>("caixa/atual")).DinheiroEsperado);
        await Http.FalharAsync(Post, $"entregadores/{motoboy}/acerto", acerto);
        await Http.FalharAsync(Post, $"entregadores/{motoboy}/acerto", acerto with { ChaveIdempotencia = Guid.NewGuid() });

        var venda = await VendaAsync(pedido);
        Assert.Equal((StatusVenda.FECHADA, 0m, 45m), (venda.Venda.Status, venda.Saldo, venda.Total));
        var depois = await Http.ObterAsync<Painel>("relatorios/painel");
        Assert.Equal((45m, 1m, 5m, 0m, 0m), (depois.Vendas.Faturamento - antes.Vendas.Faturamento, depois.Vendas.Entregas - antes.Vendas.Entregas, depois.Vendas.TaxasEntrega - antes.Vendas.TaxasEntrega,
            depois.Vendas.Pessoas - antes.Vendas.Pessoas, depois.Vendas.Mesas - antes.Vendas.Mesas));
        Assert.Equal(depois.Vendas.Faturamento, depois.Pagamentos.Sum(p => p.Total));
        Assert.Equal(1, depois.Entregas!.Entregues - (antes.Entregas?.Entregues ?? 0));
    }

    [Fact]
    public async Task Pedido_pago_antes_so_encerra_na_entrega_e_repasse_pode_ir_para_contas_a_pagar()
    {
        await PrepararAsync();
        var pix = await MeioAsync(TipoMeioPagamento.PIX);
        var pedido = await PedidoAsync(Dados(), await ProdutoAsync());
        var pago = await Http.EnviarAsync<PagamentoRealizado>(Post, $"salao/vendas/{pedido}/pagamentos", new RegistrarPagamento(pedido, pix));
        Assert.Equal((45m, 0m, false), (pago.ValorPago, pago.Saldo, pago.MesaFechada));
        Assert.EndsWith("venda_com_pagamento", await Http.FalharAsync(Post, $"entregas/{pedido}/cancelar", new CancelarEntrega(0, "Desistiu", true)));

        var (motoboy, celular) = await EntregadorAsync();
        await SairAsync(motoboy, pedido);
        await celular.EnviarAsync<Nada>(Post, $"entregador/entregas/{pedido}/entregue", new ConfirmarEntrega(0));
        Assert.Equal(StatusVenda.FECHADA, (await VendaAsync(pedido)).Venda.Status);
        Assert.False((await DetalheAsync(pedido)).Resumo.ComCodigo);

        var amanha = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var feito = await Http.EnviarAsync<AcertoFeito>(Post, $"entregadores/{motoboy}/acerto", new FecharAcerto(motoboy, [pedido], [], PagarDoCaixa: false, Vencimento: amanha, MeioRepasseId: pix));
        Assert.Equal((0m, 6m), (feito.Recebido, feito.Repasse));
        var titulos = await Http.ObterAsync<ListaTitulos>("titulos?tipo=PAGAR&status=ABERTO&busca=Motoboy");
        Assert.Contains(titulos.Pagina.Itens, t => t.ValorBruto == 6 && t.DataVencimento == amanha);
    }

    [Fact]
    public async Task Nao_entregue_volta_para_a_fila_e_cancelamento_devolve_o_estoque()
    {
        await PrepararAsync();
        var produto = await ProdutoAsync();
        var pedido = await PedidoAsync(Dados(), produto, 3);
        var (motoboy, celular) = await EntregadorAsync();
        await SairAsync(motoboy, pedido);
        Assert.EndsWith("entregas_em_rota", await celular.FalharAsync(Delete, "entregador/turno"));
        await celular.EnviarAsync<Nada>(Post, $"entregador/entregas/{pedido}/nao-entregue", new RegistrarNaoEntregue(0, "Ninguém atendeu"));
        await Http.EnviarAsync<Nada>(Post, $"entregas/{pedido}/reenviar");
        await SairAsync(motoboy, pedido);
        Assert.Equal(2, (await DetalheAsync(pedido)).Resumo.Tentativas);
        await Http.EnviarAsync<Nada>(Post, $"entregas/{pedido}/nao-entregue", new RegistrarNaoEntregue(0, "Endereço errado"));
        await Http.EnviarAsync<Nada>(Post, $"entregas/{pedido}/cancelar", new CancelarEntrega(0, "Endereço errado", true));
        Assert.Equal(50, (await Http.ObterAsync<ProdutoDados>($"produtos/{produto}")).EstoqueAtual);
        Assert.Equal(StatusVenda.CANCELADA, (await VendaAsync(pedido)).Venda.Status);
        await celular.EnviarAsync<Nada>(Delete, "entregador/turno");
    }

    [Fact]
    public async Task Taxa_sai_da_distancia_e_fora_da_area_exige_valor_informado()
    {
        await PrepararAsync();
        Assert.Equal((5m, 40, false), await Http.ObterAsync<Cotacao>($"entregas/cotacao?latitude=-22.135&longitude=-51.39") is var c ? (c.Taxa, c.Minutos, c.ForaDaArea) : default);
        var longe = new Ponto(-22.300000m, -51.390000m);
        Assert.EndsWith("fora_da_area", await Http.FalharAsync(Post, "entregas", new CriarEntrega(Dados(ponto: longe))));
        var id = await Http.EnviarAsync<long>(Post, "entregas", new CriarEntrega(Dados(ponto: longe, taxa: 25)));
        Assert.Equal(25, (await VendaAsync(id)).Total);
        await Http.EnviarAsync<Nada>(Put, $"entregas/{id}", new AlterarEntrega(id, Dados()));
        Assert.Equal(5, (await VendaAsync(id)).Total);
        // Pedido sem itens não sai, e venda de entrega não usa as operações do salão.
        var (motoboy, _) = await EntregadorAsync();
        Assert.EndsWith("pedido_vazio", await Http.FalharAsync(Post, "entregas/saidas", new DespacharEntregas(motoboy, [id])));
        Assert.EndsWith("venda_entrega", await Http.FalharAsync(Post, $"salao/vendas/{id}/fechar"));
        await Http.EnviarAsync<Nada>(Post, $"entregas/{id}/cancelar", new CancelarEntrega(0, "Teste", false));
    }

    [Fact]
    public async Task Telefone_reconhece_o_cliente_e_cep_fora_do_ar_nao_atrapalha()
    {
        await PrepararAsync();
        var telefone = Telefone();
        var (a, b) = (await Http.EnviarAsync<long>(Post, "entregas", new CriarEntrega(Dados(telefone))), await Http.EnviarAsync<long>(Post, "entregas", new CriarEntrega(Dados(telefone))));
        Assert.Equal((await VendaAsync(a)).Venda.ClienteId, (await VendaAsync(b)).Venda.ClienteId);
        var conhecido = await Http.ObterAsync<Destinatario?>($"entregas/destinatario?telefone={telefone}");
        Assert.Equal(("Rua de Teste", Destino.Latitude), (conhecido!.Endereco, conhecido.Latitude));
        Assert.Null(await Http.ObterAsync<Destinatario?>("entregas/destinatario?telefone=11900000000"));

        Assert.Equal(("Rua de Teste", -22.1256m, "SP"), await Http.ObterAsync<EnderecoCep?>("entregas/cep/19010-000") is { } c ? (c.Endereco, c.Latitude!.Value, c.Uf) : default);
        Assert.Null(await Http.ObterAsync<EnderecoCep?>("entregas/cep/19020000"));
        Assert.Null(await Http.ObterAsync<EnderecoCep?>("entregas/cep/00000000"));
        foreach (var id in (long[])[a, b]) await Http.EnviarAsync<Nada>(Post, $"entregas/{id}/cancelar", new CancelarEntrega(0, "Teste", false));
    }

    // ------------------------------------------------------------ rastreamento
    [Fact]
    public async Task Mapa_mostra_a_ultima_posicao_e_so_durante_o_turno()
    {
        await PrepararAsync();
        var (id, celular) = await EntregadorAsync(turno: false);
        LeituraGps Leitura(decimal lat, int segundosAtras, int precisao = 10) => new(lat, Loja.Longitude, precisao, 30, DateTime.UtcNow.AddSeconds(-segundosAtras));
        Assert.False(await celular.EnviarAsync<bool>(Post, "entregador/posicoes", new[] { Leitura(-22.13m, 0) }));
        Assert.Equal(0, await api.SqlAsync<long>($"select count(*) from entregador_posicao p join entregador_turno t on t.id = p.turno_id where t.entregador_id = {id}"));

        Assert.EndsWith("aviso_pendente", await celular.FalharAsync(Post, "entregador/turno"));
        // A gerência pode abrir o turno, mas sem o aviso lido a posição não é aceita.
        await Http.EnviarAsync<Nada>(Post, $"entregadores/{id}/turno");
        Assert.False(await celular.EnviarAsync<bool>(Post, "entregador/posicoes", new[] { Leitura(-22.13m, 0) }));
        await celular.EnviarAsync<Nada>(Post, "entregador/aviso");
        Assert.True((await NoMapaAsync(id)).SemSinal);
        await Task.Delay(1200);
        // Fora de ordem, repetida, imprecisa e anterior ao turno: vale só a mais nova das boas, e o trajeto não fica.
        var (nova, velha) = (Leitura(-22.138m, 0), Leitura(-22.130m, 1));
        Assert.True(await celular.EnviarAsync<bool>(Post, "entregador/posicoes", new[] { nova, velha, velha, Leitura(-22.5m, 0, 3000), Leitura(-22.6m, 600) }));
        var e = await NoMapaAsync(id);
        Assert.Equal((-22.138m, 2.00m, SituacaoEntregador.VOLTANDO, false), (e.Latitude, e.DistanciaKm, e.Situacao, e.SemSinal));
        Assert.Equal(1, await api.SqlAsync<long>($"select count(*) from entregador_posicao p join entregador_turno t on t.id = p.turno_id where t.entregador_id = {id}"));

        await celular.EnviarAsync<Nada>(Delete, "entregador/turno");
        Assert.Equal(0, await api.SqlAsync<long>($"select count(*) from entregador_posicao p join entregador_turno t on t.id = p.turno_id where t.entregador_id = {id}"));
        Assert.False(await celular.EnviarAsync<bool>(Post, "entregador/posicoes", new[] { Leitura(-22.13m, 0) }));
        Assert.DoesNotContain((await Http.ObterAsync<MapaEntregas>("entregas/mapa")).Entregadores, x => x.Id == id);
    }

    [Fact]
    public async Task Aplicativo_de_localizacao_usa_a_propria_chave()
    {
        await PrepararAsync();
        var (id, celular) = await EntregadorAsync();
        var chave = await celular.EnviarAsync<ChaveRastreador>(Post, "entregador/rastreador");
        async Task<HttpResponseMessage> EnviarAsync(string senha, string corpo)
        {
            using var app = api.Anonimo();
            app.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{id}:{senha}")));
            return await app.PostAsync("/api/v1/rastreio/rastreador", new StringContent(corpo, Encoding.UTF8, "application/json"));
        }
        var agora = DateTimeOffset.UtcNow.AddSeconds(1).ToUnixTimeSeconds();
        var posicao = $$"""{"_type":"location","lat":-22.131,"lon":-51.39,"tst":{{agora}},"acc":14,"vel":38,"batt":80,"conn":"m"}""";
        Assert.Equal(HttpStatusCode.Unauthorized, (await EnviarAsync("errada", posicao)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EnviarAsync(chave.Chave, posicao)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await EnviarAsync(chave.Chave, """{"_type":"lwt","tst":1}""")).StatusCode);
        Assert.Equal((-22.131m, 38), await NoMapaAsync(id) is var e ? (e.Latitude!.Value, e.Velocidade!.Value) : default);
        await celular.EnviarAsync<ChaveRastreador>(Post, "entregador/rastreador");
        Assert.Equal(HttpStatusCode.Unauthorized, (await EnviarAsync(chave.Chave, posicao)).StatusCode);
    }

    [Fact]
    public async Task Cliente_acompanha_sem_login_e_so_ve_o_entregador_em_rota()
    {
        await PrepararAsync();
        var pedido = await PedidoAsync(Dados(), await ProdutoAsync());
        var (motoboy, celular) = await EntregadorAsync();
        await celular.EnviarAsync<bool>(Post, "entregador/posicoes", new[] { new LeituraGps(-22.121m, Loja.Longitude, 10, null, DateTime.UtcNow) });
        var d = await DetalheAsync(pedido);
        using var cliente = api.Anonimo();
        Task<Rastreio> VerAsync() => cliente.ObterAsync<Rastreio>($"rastreio/{d.Token}");

        var antes = await VerAsync();
        Assert.Equal((StatusEntrega.PREPARO, d.Codigo, null, null), (antes.Status, antes.Codigo, antes.Entregador, antes.EntregadorLatitude));
        await SairAsync(motoboy, pedido);
        var durante = await VerAsync();
        Assert.Equal(("Motoboy", -22.121m), (durante.Entregador, durante.EntregadorLatitude));
        await cliente.FalharAsync(Post, $"rastreio/{d.Token}/avaliacao", new AvaliarEntrega(default, 5));
        await celular.EnviarAsync<Nada>(Post, $"entregador/entregas/{pedido}/entregue", new ConfirmarEntrega(0, d.Codigo));
        var depois = await VerAsync();
        Assert.Equal((StatusEntrega.ENTREGUE, null, null), (depois.Status, depois.Codigo, depois.EntregadorLatitude));
        await cliente.EnviarAsync<Nada>(Post, $"rastreio/{d.Token}/avaliacao", new AvaliarEntrega(default, 5, "Chegou quente"));
        await cliente.FalharAsync(Post, $"rastreio/{d.Token}/avaliacao", new AvaliarEntrega(default, 1));
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.ChamarAsync(Get, $"rastreio/{Guid.NewGuid()}")).StatusCode);
        await api.SqlAsync<long>($"with x as (update entrega set concluida_em = now() - interval '25 hours', saiu_em = now() - interval '26 hours' where venda_id = {pedido} returning 1) select count(*) from x");
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.ChamarAsync(Get, $"rastreio/{d.Token}")).StatusCode);
    }

    // ------------------------------------------------------------ acesso
    [Fact]
    public async Task Entregador_so_alcanca_o_que_e_dele()
    {
        await PrepararAsync();
        var pedido = await PedidoAsync(Dados(), await ProdutoAsync());
        var ((dono, _), (_, outro)) = (await EntregadorAsync(), await EntregadorAsync());
        await SairAsync(dono, pedido);
        Assert.EndsWith("nao_encontrado", await outro.FalharAsync(Post, $"entregador/entregas/{pedido}/entregue", new ConfirmarEntrega(0)));
        foreach (var caminho in (string[])["entregas/mapa", $"entregas/{pedido}", "entregadores", "clientes", "salao/mesas", $"salao/vendas/{pedido}", "produtos", "caixa/atual", "meios-pagamento", "titulos?tipo=PAGAR", "relatorios/painel", "usuarios", "parametros", "sefaz"])
            Assert.Equal(HttpStatusCode.Forbidden, (await outro.ChamarAsync(Get, caminho)).StatusCode);
        // A equipe, por sua vez, não usa a tela do entregador; e o cadastro de usuários não cria nem altera entregadores.
        Assert.Equal(HttpStatusCode.Forbidden, (await Http.ChamarAsync(Get, "entregador")).StatusCode);
        await Http.FalharAsync(Post, "usuarios", new SalvarUsuario(null, $"x{Guid.NewGuid():N}"[..12], "senha-qualquer-1", NivelAcesso.ENTREGADOR, null));
        var usuario = (await Http.ObterAsync<List<EntregadorDto>>("entregadores")).Single(e => e.Id == dono).UsuarioId;
        await Http.FalharAsync(Put, $"usuarios/{usuario}", new SalvarUsuario(usuario, $"x{Guid.NewGuid():N}"[..12], null, NivelAcesso.ADMINISTRADOR, null));
        var atendente = await api.CriarUsuarioAsync(NivelAcesso.ATENDENTE);
        await atendente.ObterAsync<MapaEntregas>("entregas/mapa");
        Assert.Equal(HttpStatusCode.Forbidden, (await atendente.ChamarAsync(Post, $"entregadores/{dono}/acerto", new FecharAcerto(dono, [pedido], []))).StatusCode);
    }

    /// <summary>Endpoint novo sem restrição de perfil não passa: ou é da equipe, ou é do entregador, ou é público de propósito.</summary>
    [Fact]
    public void Todo_endpoint_declara_quem_pode_usar()
    {
        var publicos = new List<string>();
        foreach (var e in api.Servicos.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>().Endpoints.OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>().Where(e => e.RoutePattern.RawText!.StartsWith("api/")))
        {
            if (e.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is not null) publicos.Add(e.RoutePattern.RawText!);
            else Assert.Contains(e.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>(), a => a.Roles is not null);
        }
        Assert.Equal(["api/v1/Auth/login", "api/v1/privacidade/aviso", "api/v1/rastreio/rastreador", "api/v1/rastreio/{token:guid}", "api/v1/rastreio/{token:guid}/avaliacao"], publicos.Distinct().Order(StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Relatorio_soma_o_mesmo_nas_quebras_e_limpeza_encerra_turno_esquecido()
    {
        await PrepararAsync();
        var pedido = await PedidoAsync(Dados(), await ProdutoAsync());
        var (motoboy, celular) = await EntregadorAsync();
        await SairAsync(motoboy, pedido);
        await celular.EnviarAsync<Nada>(Post, $"entregador/entregas/{pedido}/entregue", new ConfirmarEntrega(0));
        await Http.EnviarAsync<AcertoFeito>(Post, $"entregadores/{motoboy}/acerto", new FecharAcerto(motoboy, [pedido], [new PagamentoAcerto(pedido, await MeioAsync(TipoMeioPagamento.PIX))], PagarDoCaixa: false,
            Vencimento: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), MeioRepasseId: await MeioAsync(TipoMeioPagamento.PIX)));
        var hoje = DateTime.UtcNow;
        var r = await Http.ObterAsync<RelatorioEntregasDto>($"relatorios/entregas?de={hoje.AddDays(-3):yyyy-MM-dd}&ate={hoje.AddDays(1):yyyy-MM-dd}");
        Assert.True(r.Resumo is { Entregues: > 0, NoPrazo: > 0, HorasDeTurno: > 0, Participacao: > 0 });
        Assert.Equal((r.Resumo.Entregues, r.Resumo.Repasses, r.Resumo.Faturamento), (r.Entregadores.Sum(x => x.Entregues), r.Entregadores.Sum(x => x.Repasses), r.Entregadores.Sum(x => x.Faturamento)));
        Assert.Equal(r.Resumo.Entregues, r.Distancias.Sum(x => x.Entregues));

        await api.SqlAsync<long>($"with x as (update entregador_turno set inicio = now() - interval '20 hours' where entregador_id = {motoboy} returning 1) select count(*) from x");
        await using var escopo = api.Servicos.CreateAsyncScope();
        var turnos = await escopo.ServiceProvider.GetRequiredService<IEntregadorRepository>().EncerrarEsquecidosAsync(16, default);
        Assert.True(turnos >= 1);
        Assert.Null((await Http.ObterAsync<List<EntregadorDto>>("entregadores")).Single(e => e.Id == motoboy).TurnoInicio);
    }
}
