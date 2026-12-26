using CashFood.Application.Privacidade;
using System.Globalization;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using CashFood.API.Comum;
using CashFood.Application;
using CashFood.Application.Comum;
using CashFood.Infrastructure;
using CashFood.Infrastructure.Persistencia;
using CashFood.Infrastructure.Seguranca;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Npgsql;
using Serilog;
using Serilog.Core;
using Serilog.Events;

// Valores e datas nas mensagens de erro saem no formato brasileiro, qualquer que seja o locale do servidor.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("pt-BR");

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSerilog((sp, c) => c.ReadFrom.Configuration(builder.Configuration).ReadFrom.Services(sp).Enrich.FromLogContext().Enrich.With<SemToken>()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioAtual, UsuarioAtual>();
builder.Services.AddExceptionHandler<TratadorExcecoes>();
builder.Services.AddProblemDetails();
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddHealthChecks().AddCheck<BancoHealthCheck>("banco");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<IOptions<JwtOpcoes>>((o, jwt) =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Value.Emissor, ValidAudience = jwt.Value.Audiencia, IssuerSigningKey = jwt.Value.ChaveAssinatura,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256], NameClaimType = "name", RoleClaimType = "role", ClockSkew = TimeSpan.FromSeconds(30)
    };
    // Usuário inativado ou com nível alterado perde o acesso na hora, sem esperar o token expirar.
    o.Events = new JwtBearerEvents
    {
        OnTokenValidated = async c =>
        {
            var db = c.HttpContext.RequestServices.GetRequiredService<SessaoDb>();
            var valido = long.TryParse(c.Principal?.FindFirst("sub")?.Value, out var id) && await db.ValorAsync<bool>(
                "select exists (select 1 from usuario where id = @id and ativo and nivel = @nivel)", new { id, nivel = c.Principal!.FindFirst("role")?.Value }, c.HttpContext.RequestAborted);
            if (!valido) c.Fail("Usuário inativo ou com acesso alterado.");
        }
    };
});
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "CashFood API", Version = "v1", Description = "Gestão de restaurantes e lanchonetes." });
    o.CustomSchemaIds(t => t.ToString().Replace('+', '.'));
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT", Description = "Token de POST /api/v1/auth/login" });
    o.AddSecurityRequirement(documento => new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", documento)] = [] });
});

var app = builder.Build();

await using (var escopo = app.Services.CreateAsyncScope())
    await escopo.ServiceProvider.GetRequiredService<Migrador>().ExecutarAsync();

app.UseSerilogRequestLogging(o => o.GetMessageTemplateProperties = (http, _, ms, status) =>
[
    new("RequestMethod", new ScalarValue(http.Request.Method)), new("RequestPath", new ScalarValue(CaminhoSeguro.Mascarar(http.Request.Path))),
    new("StatusCode", new ScalarValue(status)), new("Elapsed", new ScalarValue(ms))
]);
app.UseExceptionHandler();
if (app.Configuration.GetValue<bool>("Swagger:Habilitado"))
{
    app.UseSwagger();
    app.UseSwaggerUI(o => o.DocumentTitle = "CashFood API");
}
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");
await app.RunAsync();

/// <summary>O caminho da requisição acompanha todo registro; sem isto, o endereço de acompanhamento do cliente iria junto.</summary>
internal sealed class SemToken : ILogEventEnricher
{
    public void Enrich(LogEvent evento, ILogEventPropertyFactory fabrica)
    {
        if (evento.Properties.TryGetValue("RequestPath", out var v) && v is ScalarValue { Value: string caminho }) evento.AddOrUpdateProperty(new("RequestPath", new ScalarValue(CaminhoSeguro.Mascarar(caminho))));
    }
}

internal sealed class BancoHealthCheck(NpgsqlDataSource fonte) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var comando = fonte.CreateCommand("select 1");
            await comando.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (NpgsqlException e)
        {
            return HealthCheckResult.Unhealthy("Banco indisponível", e);
        }
    }
}

public partial class Program;
