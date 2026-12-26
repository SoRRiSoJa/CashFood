using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using CashFood.Application.Cadastros;
using CashFood.Application.Relatorios;
using CashFood.Domain.Comum;
using CashFood.Web.Api;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Refit;

namespace CashFood.Tests.Integracao;

/// <summary>O cliente Refit do Web contra a API real: um caminho ou parâmetro com nome errado aparece aqui, não na tela.</summary>
[Collection("api")]
public sealed partial class ClienteWebTests(ApiFixture api)
{
    private ICashFoodApi Cliente(HttpClient origem)
    {
        var http = api.Anonimo();
        http.BaseAddress = new Uri("http://localhost/api/v1");
        http.DefaultRequestHeaders.Authorization = origem.DefaultRequestHeaders.Authorization;
        return RestService.ForGenerated<ICashFoodApi>(http, ConfiguracaoApi.Ajustes());
    }

    private ICashFoodApi Admin() => Cliente(api.Admin);

    [Fact]
    public void Todo_metodo_do_cliente_tem_rota_e_parametros_na_api()
    {
        var rotas = api.Servicos.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Select(m => (Rota: $"{m} {Normal(e.RoutePattern.RawText!)}", Acao: e.Metadata.GetMetadata<ControllerActionDescriptor>()!)))
            .ToLookup(x => x.Rota, x => x.Acao);
        var falhas = new List<string>();
        foreach (var metodo in typeof(ICashFoodApi).GetInterfaces().SelectMany(i => i.GetMethods()))
        {
            var http = metodo.GetCustomAttribute<HttpMethodAttribute>()!;
            // O mesmo método serve a clientes, fornecedores e funcionários.
            foreach (var caminho in http.Path.Contains("{papel}") ? ["/clientes", "/fornecedores", "/funcionarios"] : new[] { "" })
            {
                var rota = $"{http.Method} {Normal("api/v1" + http.Path.Replace("/{papel}", caminho))}";
                if (rotas[rota].FirstOrDefault() is not { } acao) { falhas.Add($"{metodo.Name}: não existe {rota}"); continue; }
                var aceitos = acao.Parameters.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                falhas.AddRange(metodo.GetParameters()
                    .Where(p => p.ParameterType != typeof(CancellationToken) && p.GetCustomAttribute<BodyAttribute>() is null && p.GetCustomAttribute<HeaderAttribute>() is null && !http.Path.Contains($"{{{p.Name}}}"))
                    .Select(p => p.GetCustomAttribute<AliasAsAttribute>()?.Name ?? p.Name!).Where(n => !aceitos.Contains(n)).Select(n => $"{metodo.Name}: {rota} não recebe '{n}'"));
            }
        }
        Assert.Empty(falhas);
    }

    [Fact]
    public async Task Consultas_enviam_filtros_enums_e_datas()
    {
        var web = Admin();
        var insumos = await web.ProdutosAsync(null, [TipoProduto.INSUMO, TipoProduto.MERCADORIA], null, false, false, 1, 200, default);
        Assert.NotEmpty(insumos.Itens);
        Assert.All(insumos.Itens, p => Assert.True(p.Tipo is TipoProduto.INSUMO or TipoProduto.MERCADORIA));
        Assert.Equal((await web.TodosProdutosAsync([TipoProduto.INSUMO], default)).Count, insumos.Itens.Count(p => p.Tipo == TipoProduto.INSUMO));

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var dias = await web.FaturamentoAsync(hoje.AddDays(-6), hoje.AddDays(-3), default);
        Assert.All(dias, d => Assert.InRange(d.Dia, hoje.AddDays(-6), hoje.AddDays(-3)));
        Assert.NotNull(await web.PainelAsync(PeriodoPainel.SETE_DIAS, default));
        // Barra e acento viajam escapados na busca.
        Assert.Empty((await web.PessoasAsync("clientes", "não/existe & nada", false, 1, 10, default)).Itens);
    }

    [Fact]
    public async Task Recusa_da_api_vira_resultado_e_sessao_expirada_vira_excecao()
    {
        var web = Admin();
        Assert.Null(await Chamadas.OuNulo(web.VendaAsync(999_999, default)));
        var invalida = await Chamadas.Tentar(web.CriarCategoriaAsync(new SalvarCategoria(null, ""), default));
        Assert.Equal(TipoErro.Validacao, invalida.Erro!.Tipo);
        Assert.NotEmpty(invalida.Erro.Campos!);
        var senha = await Chamadas.Tentar(web.EntrarAsync(new("admin", "errada-errada"), default));
        Assert.Equal(TipoErro.NaoAutorizado, senha.Erro!.Tipo);
        await Assert.ThrowsAsync<SessaoExpiradaException>(() => Cliente(api.Anonimo()).MesasAsync(default));
    }

    [Fact]
    public async Task Coordenada_na_consulta_usa_ponto_mesmo_em_portugues()
    {
        var web = Admin();
        await web.SalvarAreaEntregaAsync(new(-22.12m, -51.39m, [new(3, 5, 40)]), default);
        var antes = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new("pt-BR");
        try { Assert.Equal(1.67m, (await web.CotarEntregaAsync(-22.135m, -51.39m, default)).DistanciaKm); }
        finally { CultureInfo.CurrentCulture = antes; }
    }

    [Fact]
    public async Task Comando_sem_corpo_de_resposta_e_arquivo_funcionam()
    {
        var web = Admin();
        await web.SalvarParametrosAsync(await web.ParametrosAsync(default), default);
        var bytes = "isto não é um xml"u8.ToArray();
        var arquivo = await Chamadas.Tentar(web.ImportarXmlAsync(new StreamPart(new MemoryStream(bytes), "nota.xml", "application/octet-stream"), default));
        // Chegou à API e foi recusado pelo conteúdo, não por falta do campo.
        Assert.Contains("XML", arquivo.Erro!.Mensagem, StringComparison.OrdinalIgnoreCase);
        var id = await web.CriarCategoriaAsync(new SalvarCategoria(null, $"C{Guid.NewGuid():N}"[..10]), default);
        await web.ExcluirCategoriaAsync(id, default);
        await web.CaixaAtualAsync(default);
    }

    private static string Normal(string rota) => Parametro().Replace(rota.Trim('/').ToLowerInvariant(), "{}");

    [GeneratedRegex(@"\{[^}]*\}")] private static partial Regex Parametro();
}
