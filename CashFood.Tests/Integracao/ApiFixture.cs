using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CashFood.Application.Seguranca;
using CashFood.Domain.Comum;
using CashFood.Infrastructure.Entregas;
using CashFood.Infrastructure.Notas;
using CashFood.Tests.Dados;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(CashFood.Tests.Integracao.ApiFixture))]

namespace CashFood.Tests.Integracao;

/// <summary>API completa sobre um PostgreSQL descartável, com as migrations, os seeds e a carga de demonstração reais.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string SenhaAdmin = "senha-de-teste-123";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly PostgreSqlContainer _banco = new PostgreSqlBuilder("postgres:19").Build();
    private WebApplicationFactory<Program> _app = null!;
    public HttpClient Admin { get; private set; } = null!;
    public SefazFalsa Sefaz { get; } = new();
    /// <summary>Falso começa como uma casa nova: só o cadastro básico, sem produto nem venda.</summary>
    public bool Demo { get; init; } = true;

    public async ValueTask InitializeAsync()
    {
        await _banco.StartAsync();
        _app = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Production")
            .UseSetting("ConnectionStrings:CashFood", _banco.GetConnectionString())
            .UseSetting("Jwt:Chave", "chave-exclusiva-dos-testes-com-mais-de-32-caracteres")
            .UseSetting("Seed:AdminSenha", SenhaAdmin)
            .UseSetting("Seed:Demo", Demo ? "true" : "false")
            .UseSetting("Sefaz:Automatico", "false")
            .UseSetting("Sefaz:SegundosAposCiencia", "0")
            .UseSetting("Serilog:MinimumLevel:Default", "Error")
            .ConfigureTestServices(s => s.AddSingleton<ISefazTransporte>(Sefaz).AddHttpClient(EntregasExtensoes.ClienteCep).ConfigurePrimaryHttpMessageHandler(() => new CepFalso())));
        Admin = await EntrarAsync("admin", SenhaAdmin);
    }

    public IServiceProvider Servicos => _app.Services;

    /// <summary>Ligação direta com a API, sem rede, para outro programa consumi-la.</summary>
    public HttpMessageHandler Canal() => _app.Server.CreateHandler();

    public HttpClient Anonimo() => _app.CreateClient();

    public async Task<HttpClient> EntrarAsync(string login, string senha)
    {
        var cliente = _app.CreateClient();
        var sessao = await cliente.EnviarAsync<SessaoDto>(HttpMethod.Post, "auth/login", new Entrar(login, senha));
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessao.Token);
        return cliente;
    }

    public async Task<HttpClient> CriarUsuarioAsync(NivelAcesso nivel)
    {
        var login = $"u{Guid.NewGuid():N}"[..12];
        await Admin.EnviarAsync<long>(HttpMethod.Post, "usuarios", new SalvarUsuario(null, login, "outra-senha-456", nivel, null));
        return await EntrarAsync(login, "outra-senha-456");
    }

    public async Task<T> SqlAsync<T>(string sql)
    {
        await using var conexao = new NpgsqlConnection(_banco.GetConnectionString());
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);
        return (T)(await comando.ExecuteScalarAsync())!;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        await _banco.DisposeAsync();
    }
}

public static class HttpExtensoes
{
    public static Task<HttpResponseMessage> ChamarAsync(this HttpClient http, HttpMethod metodo, string caminho, object? corpo = null) =>
        http.SendAsync(new HttpRequestMessage(metodo, $"/api/v1/{caminho}") { Content = corpo is null ? null : JsonContent.Create(corpo, corpo.GetType(), options: ApiFixture.Json) });

    public static async Task<T> EnviarAsync<T>(this HttpClient http, HttpMethod metodo, string caminho, object? corpo = null)
    {
        using var r = await http.ChamarAsync(metodo, caminho, corpo);
        Assert.True(r.IsSuccessStatusCode, $"{metodo} {caminho}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return r.StatusCode == System.Net.HttpStatusCode.NoContent ? default! : (await r.Content.ReadFromJsonAsync<T>(ApiFixture.Json))!;
    }

    public static Task<T> ObterAsync<T>(this HttpClient http, string caminho) => http.EnviarAsync<T>(HttpMethod.Get, caminho);

    public static async Task<string> FalharAsync(this HttpClient http, HttpMethod metodo, string caminho, object? corpo = null)
    {
        using var r = await http.ChamarAsync(metodo, caminho, corpo);
        Assert.False(r.IsSuccessStatusCode, $"{metodo} {caminho} deveria falhar.");
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString()!;
    }

    public static Task<HttpResponseMessage> EnviarXmlAsync(this HttpClient http, string xml) =>
        http.EnviarArquivoAsync(HttpMethod.Post, "notas/importacoes", Encoding.UTF8.GetBytes(xml));

    public static async Task<HttpResponseMessage> EnviarArquivoAsync(this HttpClient http, HttpMethod metodo, string caminho, byte[] arquivo, string? campo = null, string valor = "")
    {
        using var corpo = new MultipartFormDataContent { { new ByteArrayContent(arquivo), "arquivo", "arquivo.dat" } };
        if (campo is not null) corpo.Add(new StringContent(valor), campo);
        return await http.SendAsync(new HttpRequestMessage(metodo, $"/api/v1/{caminho}") { Content = corpo });
    }

    public static async Task<string> ErroAsync(this Task<HttpResponseMessage> chamada)
    {
        using var r = await chamada;
        Assert.False(r.IsSuccessStatusCode, "A chamada deveria falhar.");
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString()!["urn:cashfood:".Length..];
    }
}
