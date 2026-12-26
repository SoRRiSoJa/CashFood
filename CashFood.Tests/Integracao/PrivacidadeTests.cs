using System.Net;
using System.Text.Json;
using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Comum;
using CashFood.Application.Entregas;
using CashFood.Application.Privacidade;
using CashFood.Application.Seguranca;
using CashFood.Domain.Comum;
using CashFood.Domain.Entregas;

namespace CashFood.Tests.Integracao;

[Collection("api")]
public sealed class PrivacidadeTests(ApiFixture api)
{
    private static readonly HttpMethod Post = HttpMethod.Post, Put = HttpMethod.Put;
    private HttpClient Http => api.Admin;

    private static string Telefone() => $"18{Random.Shared.NextInt64(900_000_000, 999_999_999)}";

    private async Task<long> ClienteAsync(string nome, string telefone, string? documento = null) => await Http.EnviarAsync<long>(Post, "clientes", new SalvarParceiro(Papel.CLIENTE, null, new PessoaDados
    {
        Nome = nome, Documento = documento, Rg = "123456789", Sexo = Sexo.FEMININO, DataNascimento = new DateOnly(1990, 1, 2), Email = "titular@exemplo.com.br", Endereco = "Rua do Titular",
        Telefones = [new TelefoneDto { Ddd = telefone[..2], Numero = telefone[2..] }]
    }, "Prefere mesa na janela"));

    private async Task<long> EntregaAsync(string nome, string telefone)
    {
        if (await Http.ObterAsync<CaixaDto?>("caixa/atual") is null) await Http.EnviarAsync<long>(Post, "caixa/abrir", new AbrirCaixa(100));
        await Http.EnviarAsync<Nada>(Put, "entregas/area", new AreaEntrega(-22.12m, -51.39m, [new(3, 5, 40), new(8, 9, 60)]));
        return await Http.EnviarAsync<long>(Post, "entregas", new CriarEntrega(new EntregaDados
        {
            Destinatario = nome, Telefone = telefone, Endereco = "Rua Secreta", Numero = "10", Bairro = "Centro", Referencia = "Portão azul", Latitude = -22.135m, Longitude = -51.39m
        }));
    }

    [Fact]
    public async Task Cliente_nao_guarda_rg_sexo_nem_nascimento_e_a_lista_esconde_o_cpf()
    {
        var telefone = Telefone();
        var id = await ClienteAsync("Titular Minimo", telefone, "52998224725");
        var p = (await Http.ObterAsync<ParceiroDto>($"clientes/{id}")).Pessoa;
        Assert.Equal((null, null, null), (p.Rg, p.Sexo, p.DataNascimento));
        Assert.Equal(0, await api.SqlAsync<long>($"select count(*) from pessoa where id = {id} and (rg is not null or sexo is not null or data_nascimento is not null)"));
        Assert.Equal("***982247**", (await Http.ObterAsync<Pagina<PessoaResumo>>($"clientes?busca={telefone}")).Itens.Single(x => x.Id == id).Documento);
        await Http.EnviarAsync<Nada>(Post, $"privacidade/pessoas/{id}/eliminacao");
    }

    [Fact]
    public async Task Titular_recebe_os_dados_e_depois_a_eliminacao_alcanca_as_entregas()
    {
        var (telefone, nome) = (Telefone(), $"Titular {Guid.NewGuid():N}"[..20]);
        var id = await ClienteAsync(nome, telefone);
        var pedido = await EntregaAsync(nome, telefone);
        Assert.Equal(id, await api.SqlAsync<long>($"select cliente_id from venda where id = {pedido}"));

        var dados = await Http.EnviarAsync<DadosTitular>(Post, $"privacidade/pessoas/{id}/exportacao");
        var json = JsonDocument.Parse(dados.Json).RootElement;
        Assert.Equal((nome, telefone), (json.GetProperty("cadastro").GetProperty("nome").GetString(), json.GetProperty("telefones")[0].GetString()));
        Assert.Equal("Rua Secreta", json.GetProperty("compras")[0].GetProperty("entrega").GetProperty("endereco").GetString());

        Assert.EndsWith("em_atendimento", await Http.FalharAsync(Post, $"privacidade/pessoas/{id}/eliminacao"));
        await Http.EnviarAsync<Nada>(Post, $"entregas/{pedido}/cancelar", new CancelarEntrega(pedido, "Teste", true));
        var token = await api.SqlAsync<Guid>($"select token from entrega where venda_id = {pedido}");
        await Http.EnviarAsync<Nada>(Post, $"privacidade/pessoas/{id}/eliminacao");

        // Nada que identifique sobra em nenhuma das tabelas ligadas à pessoa.
        Assert.Equal(0, await api.SqlAsync<long>($"""
            select (select count(*) from pessoa p where p.id = {id} and to_jsonb(p)::text ~ '{nome}|titular@|Rua do Titular') + (select count(*) from telefone where pessoa_id = {id})
                 + (select count(*) from cliente where pessoa_id = {id} and observacao is not null) + (select count(*) from entrega e where e.venda_id = {pedido} and to_jsonb(e)::text ~ '{nome}|{telefone}|Rua Secreta|azul|22.135')
            """));
        using var anonimo = api.Anonimo();
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync($"/api/v1/rastreio/{token}")).StatusCode);
        Assert.Empty((await Http.ObterAsync<Pagina<PessoaResumo>>($"clientes?inativos=true&busca={telefone}")).Itens);
        Assert.EndsWith("nao_encontrado", await Http.FalharAsync(Post, $"privacidade/pessoas/{id}/exportacao"));

        var registros = (await Http.ObterAsync<PainelPrivacidade>("privacidade")).Registros.Where(r => r.PessoaId == id).Select(r => r.Operacao);
        Assert.Equal([OperacaoPrivacidade.ELIMINACAO, OperacaoPrivacidade.EXPORTACAO], registros);
    }

    [Fact]
    public async Task Entrega_perde_a_identificacao_quando_o_prazo_vence()
    {
        var (velha, nova) = (await EntregaAsync("Cliente Antigo", Telefone()), await EntregaAsync("Cliente Recente", Telefone()));
        foreach (var id in new[] { velha, nova }) await Http.EnviarAsync<Nada>(Post, $"entregas/{id}/cancelar", new CancelarEntrega(id, "Teste", true));
        await api.SqlAsync<long>($"with x as (update entrega set concluida_em = now() - interval '181 days' where venda_id = {velha} returning 1) select count(*) from x");
        await using var escopo = api.Servicos.CreateAsyncScope();
        Assert.True(await escopo.ServiceProvider.GetRequiredService<IPrivacidadeRepository>().AnonimizarEntregasAntigasAsync(default) >= 1);
        Assert.Equal("Cliente anonimizado|Removido|Centro", await api.SqlAsync<string>($"select destinatario || '|' || endereco || '|' || bairro from entrega where venda_id = {velha}"));
        Assert.Equal("Cliente Recente", await api.SqlAsync<string>($"select destinatario from entrega where venda_id = {nova}"));
    }

    [Fact]
    public async Task Cliente_sem_compra_ha_dois_anos_sai_e_quem_tem_contrato_fica()
    {
        var antigo = await ClienteAsync("Cliente Sumido", Telefone());
        var recente = await ClienteAsync("Cliente Novo", Telefone());
        var entregador = await Http.EnviarAsync<long>(Post, "entregadores", new SalvarEntregador(null, "Motoboy Contratado", Telefone(), Veiculo.MOTO, null, 5, $"priv{Guid.NewGuid():N}"[..14], "senha-do-motoboy"));
        await api.SqlAsync<long>($"with x as (update pessoa set criado_em = now() - interval '3 years' where id in ({antigo}, {entregador}) returning 1) select count(*) from x");
        Assert.True(await Http.EnviarAsync<int>(Post, "privacidade/clientes-inativos/eliminacao") >= 1);
        Assert.Equal("Cliente anonimizado|Cliente Novo|Motoboy Contratado", await api.SqlAsync<string>($"select string_agg(nome, '|' order by id) from pessoa where id in ({antigo}, {recente}, {entregador})"));
        Assert.EndsWith("guarda_obrigatoria", await Http.FalharAsync(Post, $"privacidade/pessoas/{entregador}/eliminacao"));
        Assert.Contains("Motoboy Contratado", (await Http.EnviarAsync<DadosTitular>(Post, $"privacidade/pessoas/{entregador}/exportacao")).Json);
    }

    [Fact]
    public async Task Aviso_e_publico_e_o_resto_so_da_gerencia()
    {
        using var anonimo = api.Anonimo();
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync("/api/v1/privacidade/aviso")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/v1/privacidade")).StatusCode);
        var login = $"atend{Guid.NewGuid():N}"[..14];
        await Http.EnviarAsync<long>(Post, "usuarios", new SalvarUsuario(null, login, "senha-de-atendente", NivelAcesso.ATENDENTE, null, true));
        var atendente = await api.EntrarAsync(login, "senha-de-atendente");
        Assert.Equal(HttpStatusCode.Forbidden, (await atendente.GetAsync("/api/v1/privacidade")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await atendente.PostAsync("/api/v1/privacidade/pessoas/1/eliminacao", null)).StatusCode);
    }

    [Fact]
    public void Endereco_de_acompanhamento_nao_vai_para_o_log() =>
        Assert.Equal("/api/v1/rastreio/***/avaliacao", CaminhoSeguro.Mascarar($"/api/v1/rastreio/{Guid.NewGuid()}/avaliacao"));
}
