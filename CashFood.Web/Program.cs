using System.Net;
using System.Threading.RateLimiting;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Http.Resilience;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSerilog((sp, c) => c.ReadFrom.Configuration(builder.Configuration).WriteTo.Console());
Formatos.Fuso = TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["FusoHorario"] ?? "America/Sao_Paulo");

var protecao = builder.Services.AddDataProtection().SetApplicationName("CashFood.Web");
if (builder.Configuration["Chaves:Pasta"] is { Length: > 0 } pasta) protecao.PersistKeysToFileSystem(new DirectoryInfo(pasta));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.LoginPath = "/Entrar";
    o.AccessDeniedPath = "/Erro";
    o.ReturnUrlParameter = "volta";
    o.SlidingExpiration = false;
    o.Cookie.Name = "cashfood";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("Gerencia", p => p.RequireRole("GERENTE", "ADMINISTRADOR"));
    o.AddPolicy("Administracao", p => p.RequireRole("ADMINISTRADOR"));
});
builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeFolder("/");
    o.Conventions.AllowAnonymousToPage("/Entrar");
    o.Conventions.AllowAnonymousToPage("/Erro");
    foreach (var gerencia in (string[])["/Produtos", "/Cozinha", "/Estoque", "/Notas", "/Financeiro", "/Cadastros", "/Relatorios"]) o.Conventions.AuthorizeFolder(gerencia, "Gerencia");
    o.Conventions.AuthorizeFolder("/Administracao", "Administracao");
}).AddMvcOptions(o =>
{
    o.ModelBinderProviders.Insert(0, new DecimalBinderProvider());
    // Quem valida é a API; o Web só converte o que foi digitado.
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    var m = o.ModelBindingMessageProvider;
    m.SetValueMustNotBeNullAccessor(_ => "Preencha este campo.");
    m.SetAttemptedValueIsInvalidAccessor((v, _) => $"\"{v}\" não é um valor válido.");
    m.SetValueIsInvalidAccessor(v => $"\"{v}\" não é um valor válido.");
    m.SetMissingBindRequiredValueAccessor(_ => "Preencha este campo.");
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<TokenHandler>();
builder.Services.AddHttpClient<ApiCliente>(c => c.BaseAddress = new Uri(builder.Configuration["Api:Url"] ?? throw new InvalidOperationException("Defina Api__Url.")))
    .AddHttpMessageHandler<TokenHandler>()
    // Repete só leitura: gravação repetida poderia lançar o consumo duas vezes.
    .AddStandardResilienceHandler().Configure(o =>
    {
        o.Retry.DisableForUnsafeHttpMethods();
        // A busca de notas espera a SEFAZ, que pode levar dezenas de segundos.
        o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(80);
        o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(90);
        o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(160);
    });

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http => http.Request is { Method: "POST", Path.Value: "/Entrar" }
        ? RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "?", _ => new() { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) })
        : RateLimitPartition.GetNoLimiter(""));
});

var app = builder.Build();
app.UseSerilogRequestLogging();
app.UseRequestLocalization(o =>
{
    o.DefaultRequestCulture = new RequestCulture(Formatos.Br);
    o.SupportedCultures = o.SupportedUICultures = [Formatos.Br];
    o.RequestCultureProviders.Clear();
});
app.Use(async (http, proximo) =>
{
    http.Response.Headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; form-action 'self'; base-uri 'self'";
    http.Response.Headers.XContentTypeOptions = "nosniff";
    http.Response.Headers["Referrer-Policy"] = "same-origin";
    try
    {
        await proximo(http);
    }
    catch (SessaoExpiradaException) when (!http.Response.HasStarted)
    {
        await http.SignOutAsync();
        http.Response.Redirect(http.Request.Method == "GET" ? $"/Entrar?volta={WebUtility.UrlEncode(http.Request.Path + http.Request.QueryString)}" : "/Entrar");
    }
});
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    ExceptionHandlingPath = "/Erro",
    SuppressDiagnosticsCallback = c => c.Exception is ApiException,
    StatusCodeSelector = e => e is ApiException { Erro.Tipo: CashFood.Domain.Comum.TipoErro.NaoEncontrado } ? 404 : e is ApiException { Erro.Tipo: CashFood.Domain.Comum.TipoErro.NaoAutorizado } ? 403 : 500
});
app.UseStatusCodePagesWithReExecute("/Erro", "?codigo={0}");
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
await app.RunAsync();
