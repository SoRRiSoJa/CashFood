using CashFood.Application.Privacidade;
using System.Net;
using System.Threading.RateLimiting;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Localization;
using Serilog;
using Serilog.Events;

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
    o.Events.OnRedirectToAccessDenied = c =>
    {
        c.Response.Redirect(c.HttpContext.User.IsInRole("ENTREGADOR") ? "/Entregador" : c.RedirectUri);
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("Gerencia", p => p.RequireRole("GERENTE", "ADMINISTRADOR"));
    o.AddPolicy("Administracao", p => p.RequireRole("ADMINISTRADOR"));
    o.AddPolicy("Entregador", p => p.RequireRole("ENTREGADOR"));
    // Página sem regra própria é da equipe: o entregador também tem login, mas só para a tela dele.
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireRole("ATENDENTE", "GERENTE", "ADMINISTRADOR").Build();
});
builder.Services.AddRazorPages(o =>
{
    o.Conventions.AllowAnonymousToPage("/Entrar");
    o.Conventions.AllowAnonymousToPage("/Erro");
    o.Conventions.AllowAnonymousToPage("/Privacidade");
    o.Conventions.AllowAnonymousToFolder("/Rastreio");
    o.Conventions.AuthorizeFolder("/Entregador", "Entregador");
    foreach (var gerencia in (string[])["/Entregas/Area", "/Entregas/Acerto"]) o.Conventions.AuthorizePage(gerencia, "Gerencia");
    foreach (var gerencia in (string[])["/Produtos", "/Cozinha", "/Estoque", "/Notas", "/Financeiro", "/Cadastros", "/Relatorios"]) o.Conventions.AuthorizeFolder(gerencia, "Gerencia");
    o.Conventions.AuthorizeFolder("/Administracao", "Administracao");
    o.Conventions.AuthorizeFolder("/DadosPessoais", "Gerencia");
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

builder.Services.AddCashFoodApi(builder.Configuration["Api:Url"] ?? throw new InvalidOperationException("Defina Api__Url."));

var mapa = builder.Configuration.GetSection(MapaOpcoes.Secao).Get<MapaOpcoes>() ?? new();
builder.Services.AddSingleton(mapa);
builder.Services.AddSingleton(builder.Configuration.GetSection(PublicoOpcoes.Secao).Get<PublicoOpcoes>() ?? new());

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
    {
        // O que não tem login: por endereço de rede e por minuto.
        var (nome, limite) = (http.Request.Method, http.Request.Path) switch
        {
            ("POST", var p) when p.StartsWithSegments("/Entrar", StringComparison.OrdinalIgnoreCase) => ("entrar", 10),
            ("POST", var p) when p.StartsWithSegments("/Rastreio", StringComparison.OrdinalIgnoreCase) => ("avaliar", 10),
            (_, var p) when p.StartsWithSegments("/Rastreio", StringComparison.OrdinalIgnoreCase) => ("rastreio", 120),
            (_, var p) when p.StartsWithSegments("/rastreador", StringComparison.OrdinalIgnoreCase) => ("rastreador", 600),
            _ => ("", 0)
        };
        return limite == 0 ? RateLimitPartition.GetNoLimiter("")
            : RateLimitPartition.GetFixedWindowLimiter($"{nome} {http.Connection.RemoteIpAddress}", _ => new() { PermitLimit = limite, Window = TimeSpan.FromMinutes(1) });
    });
});

var app = builder.Build();
app.UsePortaPublica();
app.UseSerilogRequestLogging(o => o.GetMessageTemplateProperties = (http, _, ms, status) =>
[
    new("RequestMethod", new ScalarValue(http.Request.Method)), new("RequestPath", new ScalarValue(CaminhoSeguro.Mascarar(http.Request.Path))),
    new("StatusCode", new ScalarValue(status)), new("Elapsed", new ScalarValue(ms))
]);
app.UseRequestLocalization(o =>
{
    o.DefaultRequestCulture = new RequestCulture(Formatos.Br);
    o.SupportedCultures = o.SupportedUICultures = [Formatos.Br];
    o.RequestCultureProviders.Clear();
});
app.Use(async (http, proximo) =>
{
    http.Response.Headers.ContentSecurityPolicy = $"default-src 'self'; img-src 'self' data: {mapa.Origem}; frame-ancestors 'none'; form-action 'self'; base-uri 'self'";
    http.Response.Headers.XContentTypeOptions = "nosniff";
    http.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin"; // o serviço de mapas exige saber de qual site vem o pedido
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
app.UsePaginasPublicas();
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.MapRastreador();
await app.RunAsync();
