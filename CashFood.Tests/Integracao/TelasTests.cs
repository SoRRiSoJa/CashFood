extern alias web;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Comum;
using CashFood.Application.Entregas;
using CashFood.Application.Financeiro;
using CashFood.Application.Notas;
using CashFood.Application.Seguranca;
using CashFood.Application.Vendas;
using CashFood.Domain.Comum;
using CashFood.Domain.Entregas;
using CashFood.Tests.Dados;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Http;

namespace CashFood.Tests.Integracao;

/// <summary>
/// Abre todas as telas do Web, com a API e o banco reais. Erro de Razor só aparece quando a página é montada: a compilação não acusa.
/// Tela nova sem parâmetro entra sozinha; com parâmetro, precisa de um endereço de exemplo, ou o teste falha.
/// </summary>
[Collection("api")]
public sealed partial class TelasTests
{
    private static readonly HttpMethod Post = HttpMethod.Post, Put = HttpMethod.Put;
    private static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "America/Sao_Paulo"));
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Todas_as_telas_abrem_com_a_casa_em_movimento()
    {
        await using var casa = await Casa.AbrirAsync(demo: true);
        var api = casa.Api;
        var http = api.Admin;

        // Salão: mesa vazia, com itens, com parte paga e com a conta pedida.
        await http.EnviarAsync<long>(Post, "caixa/abrir", new AbrirCaixa(100));
        var produto = await api.SqlAsync<long>("select id from produto where tipo = 'MERCADORIA' and preco_venda > 1 and estoque_atual > 40 order by id limit 1");
        var dinheiro = await api.SqlAsync<long>("select id from meio_pagamento where tipo = 'DINHEIRO' limit 1");
        var livres = (await http.ObterAsync<List<MesaMapa>>("salao/mesas")).Where(m => m.VendaId is null).Take(4).ToList();
        var mesas = new List<long>();
        foreach (var (mesa, n) in livres.Select((m, n) => (m, n)))
        {
            var venda = await http.EnviarAsync<long>(Post, $"salao/mesas/{mesa.MesaId}/abrir", new AbrirMesa(mesa.MesaId, 2));
            mesas.Add(venda);
            if (n > 0) await http.EnviarAsync<Nada>(Post, $"salao/vendas/{venda}/itens", new RegistrarConsumo(venda, [new ItemConsumo(produto, null, 2, "Sem gelo")]));
        }
        await http.EnviarAsync<PagamentoRealizado>(Post, $"salao/vendas/{mesas[2]}/pagamentos", new RegistrarPagamento(mesas[2], dinheiro, 1));
        await http.EnviarAsync<Nada>(Put, $"salao/vendas/{mesas[3]}/conta-solicitada", true);
        var fechada = await api.SqlAsync<long>("select max(id) from venda where canal = 'SALAO' and status = 'FECHADA'");

        // Entregas: um pedido em cada situação.
        var motoboy = await http.EnviarAsync<long>(Post, "entregadores", new SalvarEntregador(null, "Motoboy das Telas", "18900001111", Veiculo.MOTO, "ABC1D23", 6, "moto.telas", "senha-do-motoboy"));
        using var celular = await api.EntrarAsync("moto.telas", "senha-do-motoboy");
        using (var semAviso = await casa.EntrarAsync("moto.telas", "senha-do-motoboy")) await AbrirAsync(semAviso, ["/Entregador"]);
        await celular.EnviarAsync<Nada>(Post, "entregador/aviso");
        await celular.EnviarAsync<Nada>(Post, "entregador/turno");
        var pedidos = new Dictionary<StatusEntrega, long>();
        foreach (var status in Enum.GetValues<StatusEntrega>())
        {
            var id = pedidos[status] = await http.EnviarAsync<long>(Post, "entregas", new CriarEntrega(new EntregaDados
            {
                Destinatario = $"Cliente {status}", Telefone = $"1890000{(int)status + 2000}", Endereco = "Rua de Teste", Numero = "10", Bairro = "Centro",
                Latitude = -22.1300m, Longitude = -51.3889m, MeioPagamentoId = dinheiro, TrocoPara = 100
            }));
            await http.EnviarAsync<Nada>(Post, $"salao/vendas/{id}/itens", new RegistrarConsumo(id, [new ItemConsumo(produto, null, 1)]));
            if (status == StatusEntrega.CANCELADA) await http.EnviarAsync<Nada>(Post, $"entregas/{id}/cancelar", new CancelarEntrega(id, "Desistiu", true));
            if (status is StatusEntrega.PREPARO or StatusEntrega.CANCELADA) continue;
            await http.EnviarAsync<Nada>(Put, $"entregas/{id}/pronta", true);
            if (status == StatusEntrega.PRONTA) continue;
            await http.EnviarAsync<Nada>(Post, "entregas/saidas", new DespacharEntregas(motoboy, [id]));
            if (status == StatusEntrega.ENTREGUE) await http.EnviarAsync<Nada>(Post, $"entregas/{id}/entregue", new ConfirmarEntrega(id, null));
            if (status == StatusEntrega.NAO_ENTREGUE) await http.EnviarAsync<Nada>(Post, $"entregas/{id}/nao-entregue", new RegistrarNaoEntregue(id, "Ninguém atendeu"));
        }
        await celular.EnviarAsync<bool>(Post, "entregador/posicoes", new[] { new LeituraGps(-22.1250m, -51.3889m, 9, 30, DateTime.UtcNow) });
        foreach (var (status, id) in pedidos) Assert.Equal(status, (await http.ObterAsync<EntregaDetalhe>($"entregas/{id}")).Resumo.Status);
        var links = new List<string>();
        foreach (var id in pedidos.Values) links.Add($"/Rastreio/{await api.SqlAsync<Guid>($"select token from entrega where venda_id = {id}")}");

        // Notas: uma em conferência, uma na fila da SEFAZ e uma lançada.
        var (_, xml) = NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("A1", "Refrigerante", "UN", 10, 3));
        using var importada = await http.EnviarXmlAsync(xml);
        var conferencia = await importada.Content.ReadFromJsonAsync<Guid>(Ct);
        var cnpj = NfeExemplo.Cnpj();
        await api.SqlAsync<int>($"update parametros_sistema set cnpj = '{cnpj}' returning 1");
        using (var certificado = await http.EnviarArquivoAsync(Put, "sefaz/certificado", CertificadoExemplo.Pfx(cnpj), "senha", CertificadoExemplo.Senha)) Assert.True(certificado.IsSuccessStatusCode);
        var (chave, naFila) = NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("B1", "Suco", "UN", 10, 3));
        api.Sefaz.Emitir(naFila, chave, 30, "Fornecedor da Fila");
        await http.EnviarAsync<int>(Post, "sefaz/sincronizar");
        var (_, lancada) = NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("C1", "Água", "UN", 10, 3));
        using var outra = await http.EnviarXmlAsync(lancada);
        var importacao = await outra.Content.ReadFromJsonAsync<Guid>(Ct);
        var nota = await LancarNotaAsync(http, importacao, produto, dinheiro);

        // Extrato: uma linha com sugestão, uma sem e uma conciliada.
        var conta = await api.SqlAsync<long>("select id from conta_corrente where not conta_caixa limit 1");
        var hoje = Hoje;
        var pix = await api.SqlAsync<long>("select id from meio_pagamento where tipo = 'PIX' limit 1");
        foreach (var (nome, valor) in ((string, decimal)[])[("Fornecedor A", 81.11m), ("Fornecedor B", 82.22m)])
            await http.EnviarAsync<int>(Post, "titulos", new LancarTitulo(TipoTitulo.PAGAR, pix, nome, "Teste", null, hoje, valor, 0, 0));
        var numero = await api.SqlAsync<string>($"select coalesce(max(conta), '456789') from conta_corrente where id = {conta}");
        var linhas = string.Concat(((string[])["-81.11", "-82.22", "-3.33"]).Select((v, i) => $"<STMTTRN><DTPOSTED>{hoje:yyyyMMdd}<TRNAMT>{v}<FITID>T{i}<MEMO>LINHA {i}</STMTTRN>"));
        using (var extrato = await http.EnviarArquivoAsync(Post, "conciliacao/extratos", Encoding.UTF8.GetBytes($"<OFX><BANKACCTFROM><ACCTID>{numero}</BANKACCTFROM><BANKTRANLIST><DTEND>{hoje:yyyyMMdd}{linhas}</BANKTRANLIST></OFX>"), "contaId", conta.ToString(CultureInfo.InvariantCulture)))
            Assert.True(extrato.IsSuccessStatusCode, await extrato.Content.ReadAsStringAsync(Ct));
        async Task<long> LinhaAsync(string v) => await api.SqlAsync<long>($"select id from extrato_lancamento where conta_corrente_id = {conta} and valor = {v}");

        await http.EnviarAsync<long>(Post, "funcionarios", new SalvarFuncionario(null, new PessoaDados { Nome = "Funcionário das Telas", Documento = "52998224725" }, new DadosTrabalhistas { DataAdmissao = hoje, SalarioInicial = 2000, SalarioAtual = 2000 }));

        async Task<string> Id(string tabela, string filtro = "true", string coluna = "id") => (await api.SqlAsync<long>($"select {coluna} from {tabela} where {filtro} order by 1 limit 1")).ToString(CultureInfo.InvariantCulture);
        var ficha = await Id("ficha_tecnica", "ativo", "produto_id");
        var exemplos = new Dictionary<string, string[]>
        {
            ["/Index"] = ["/", "/?periodo=SETE_DIAS", "/?periodo=QUATRO_SEMANAS"],
            ["/Apoio"] = ["/Apoio?handler=Cidades&uf=SP", $"/Apoio?handler=Combo&id={await Id("produto", "tipo = 'COMBO'")}"],
            ["/Caixa/Index"] = ["/Caixa", $"/Caixa/{await Id("caixa", "status <> 'ABERTO'")}"],
            ["/Salao/Mesa"] = [.. mesas.Select(m => $"/Salao/Mesa/{m}"), $"/Salao/Mesa/{mesas[1]}?cliente=a"],
            ["/Salao/Conta"] = [$"/Salao/Conta/{mesas[3]}", $"/Salao/Conta/{fechada}", $"/Salao/Conta/{pedidos[StatusEntrega.EM_ROTA]}"],
            ["/Entregas/Pedido"] = [.. pedidos.Values.Select(p => $"/Entregas/Pedido/{p}")],
            ["/Entregas/Dados"] = ["/Entregas/Nova", $"/Entregas/Nova/{pedidos[StatusEntrega.PREPARO]}"],
            ["/Entregas/Entregadores"] = ["/Entregas/Entregadores", $"/Entregas/Entregadores?id={motoboy}"],
            ["/Entregas/Acerto"] = [$"/Entregas/Acerto/{motoboy}"],
            ["/Rastreio/Index"] = [.. links],
            ["/Pessoas/Lista"] = ["/Pessoas/clientes", "/Pessoas/fornecedores", "/Pessoas/funcionarios", "/Pessoas/clientes?busca=naoexiste"],
            ["/Pessoas/Editar"] = ["/Pessoas/clientes/Editar", "/Pessoas/fornecedores/Editar", "/Pessoas/funcionarios/Editar",
                $"/Pessoas/clientes/Editar/{await Id("cliente", coluna: "pessoa_id")}", $"/Pessoas/fornecedores/Editar/{await Id("fornecedor", coluna: "pessoa_id")}", $"/Pessoas/funcionarios/Editar/{await Id("funcionario", coluna: "pessoa_id")}"],
            ["/Produtos/Editar"] = ["/Produtos/Editar", "/Produtos/Editar?tipo=COMBO", $"/Produtos/Editar/{produto}", $"/Produtos/Editar/{ficha}"],
            ["/Cozinha/Ficha"] = [$"/Cozinha/Ficha/{ficha}", $"/Cozinha/Ficha/{await Id("produto", "tipo = 'PRE_PREPARO'")}"],
            ["/Cozinha/Combo"] = [$"/Cozinha/Combo/{await Id("produto", "tipo = 'COMBO'")}"],
            ["/Notas/Importar"] = [$"/Notas/Importar/{conferencia}"],
            ["/Notas/Ver"] = [$"/Notas/Ver/{nota}"],
            ["/Notas/Sefaz"] = ["/Notas/Sefaz", "/Notas/Sefaz?todas=true", $"/Notas/Sefaz?busca={NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("D1", "Chá", "UN", 1, 1)).Chave}"],
            ["/Financeiro/Titulos"] = ["/Financeiro/Pagar", "/Financeiro/Receber", "/Financeiro/Pagar?busca=naoexiste"],
            ["/Financeiro/LinhaExtrato"] = [$"/Financeiro/Conciliacao/{await LinhaAsync("-81.11")}", $"/Financeiro/Conciliacao/{await LinhaAsync("-3.33")}"],
            ["/Financeiro/Conciliacao"] = ["/Financeiro/Conciliacao", $"/Financeiro/Conciliacao?conta={conta}&status=CONCILIADO"]
        };

        var telas = casa.Telas();
        var semExemplo = telas.Where(t => t.Rota.Contains('{') && !exemplos.ContainsKey(t.Nome)).Select(t => $"{t.Nome} ({t.Rota})");
        Assert.True(!semExemplo.Any(), $"Inclua em 'exemplos' um endereço para: {string.Join(", ", semExemplo)}");
        Assert.Empty(exemplos.Keys.Except(telas.Select(t => t.Nome)));

        using var admin = await casa.EntrarAsync("admin", ApiFixture.SenhaAdmin);
        await AbrirAsync(admin, telas.Where(t => DaEquipe(t)).SelectMany(t => exemplos.GetValueOrDefault(t.Nome) ?? [$"/{t.Rota}"]));

        // O menu e alguns botões mudam com o nível de acesso.
        await http.EnviarAsync<long>(Post, "usuarios", new SalvarUsuario(null, "gerente.telas", "senha-da-gerente", NivelAcesso.GERENTE, null));
        await http.EnviarAsync<long>(Post, "usuarios", new SalvarUsuario(null, "atende.telas", "senha-do-atende", NivelAcesso.ATENDENTE, null));
        using var gerente = await casa.EntrarAsync("gerente.telas", "senha-da-gerente");
        await AbrirAsync(gerente, telas.Where(t => DaEquipe(t) && !t.Nome.StartsWith("/Administracao/", StringComparison.Ordinal)).SelectMany(t => exemplos.GetValueOrDefault(t.Nome) ?? [$"/{t.Rota}"]));
        using var atendente = await casa.EntrarAsync("atende.telas", "senha-do-atende");
        await AbrirAsync(atendente, ["/Salao", "/Caixa", "/Entregas", "/Entregas/Entregadores", "/Entregas/Historico", .. new[] { "/Salao/Mesa", "/Salao/Conta", "/Entregas/Pedido", "/Entregas/Dados" }.SelectMany(t => exemplos[t]), "/Pessoas/clientes"]);

        using var entregador = await casa.EntrarAsync("moto.telas", "senha-do-motoboy");
        await AbrirAsync(entregador, ["/Entregador"]);
        using var visitante = casa.Visitante();
        await AbrirAsync(visitante, ["/Entrar", "/Privacidade", "/Erro", .. links]);
    }

    [Fact]
    public async Task Todas_as_telas_abrem_em_uma_casa_nova()
    {
        await using var casa = await Casa.AbrirAsync(demo: false);
        using var admin = await casa.EntrarAsync("admin", ApiFixture.SenhaAdmin);
        await AbrirAsync(admin, [.. casa.Telas().Where(t => !t.Rota.Contains('{') && DaEquipe(t)).Select(t => $"/{t.Rota}"),
            "/Caixa", "/Produtos/Editar", "/Entregas/Nova", "/Financeiro/Pagar", "/Financeiro/Receber", "/Pessoas/clientes", "/Pessoas/fornecedores", "/Pessoas/funcionarios", "/Pessoas/clientes/Editar"]);
    }

    // ------------------------------------------------------------ apoio
    /// <summary>Percorre todos os endereços antes de falhar, para mostrar de uma vez tudo o que quebrou.</summary>
    private static async Task AbrirAsync(HttpClient http, IEnumerable<string> enderecos)
    {
        var falhas = new List<string>();
        foreach (var endereco in enderecos.Distinct())
        {
            using var r = await http.GetAsync(endereco, Ct);
            if (r.StatusCode != HttpStatusCode.OK) falhas.Add($"{endereco}: {(int)r.StatusCode} {r.Headers.Location}");
        }
        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }

    private static async Task<long> LancarNotaAsync(HttpClient http, Guid importacao, long produto, long meio)
    {
        var previa = await http.ObterAsync<PreviaImportacao>($"notas/importacoes/{importacao}");
        return await http.EnviarAsync<long>(Post, $"notas/importacoes/{importacao}/confirmar",
            new ConfirmarImportacao(importacao, Hoje, meio, previa.Nota.Duplicatas, null, [new VinculoItem(1, produto, null, 1, 10)]));
    }

    /// <summary>O entregador tem a própria tela, e quem já entrou não vê a de login: as duas são abertas à parte.</summary>
    private static bool DaEquipe(Tela t) => t.Nome is not ("/Entregador/Index" or "/Entrar");

    private sealed record Tela(string Nome, string Rota);

    /// <summary>API e Web ligados em memória, sobre um banco só deste teste.</summary>
    private sealed partial class Casa(ApiFixture api, WebApplicationFactory<web::Program> site) : IAsyncDisposable
    {
        public ApiFixture Api => api;

        public static async Task<Casa> AbrirAsync(bool demo)
        {
            var api = new ApiFixture { Demo = demo };
            await api.InitializeAsync();
            return new(api, new WebApplicationFactory<web::Program>().WithWebHostBuilder(b => b
                .UseEnvironment("Production")
                .UseSetting("Serilog:MinimumLevel:Default", "Error")
                .ConfigureTestServices(s =>
                {
                    s.AddDataProtection().UseEphemeralDataProtectionProvider();
                    s.ConfigureAll<HttpClientFactoryOptions>(o => o.HttpMessageHandlerBuilderActions.Add(h => h.PrimaryHandler = api.Canal()));
                })));
        }

        public List<Tela> Telas() => [.. site.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<PageActionDescriptor>() is not null)
            .Select(e => new Tela(e.Metadata.GetMetadata<PageActionDescriptor>()!.ViewEnginePath, e.RoutePattern.RawText!.TrimStart('/'))).DistinctBy(t => t.Nome)];

        public HttpClient Visitante() => site.CreateClient(new() { AllowAutoRedirect = false });

        public async Task<HttpClient> EntrarAsync(string login, string senha)
        {
            var http = Visitante();
            var pagina = await http.GetStringAsync("/Entrar", Ct);
            using var corpo = new FormUrlEncodedContent(new Dictionary<string, string> { ["Login"] = login, ["Senha"] = senha, ["__RequestVerificationToken"] = Antifalsificacao().Match(pagina).Groups[1].Value });
            using var r = await http.PostAsync("/Entrar", corpo, Ct);
            Assert.True(r.StatusCode == HttpStatusCode.Redirect, $"{login} não entrou: {(int)r.StatusCode}");
            return http;
        }

        public async ValueTask DisposeAsync()
        {
            await site.DisposeAsync();
            await api.DisposeAsync();
        }

        [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)")] private static partial Regex Antifalsificacao();
    }
}
