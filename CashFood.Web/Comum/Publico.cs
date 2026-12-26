using System.Net;
using System.Text.Json;
using CashFood.Domain.Comum;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;

namespace CashFood.Web.Comum;

/// <summary>De onde vêm as imagens do mapa. O endereço é trocável: o serviço gratuito pode mudar as regras de uso.</summary>
public sealed class MapaOpcoes
{
    public const string Secao = "Mapa";
    public string Url { get; set; } = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
    public string Credito { get; set; } = "© OpenStreetMap contributors";
    public string CreditoUrl { get; set; } = "https://www.openstreetmap.org/copyright";
    /// <summary>Onde avisar que uma rua está errada ou falta no mapa. Vazio esconde o link.</summary>
    public string? CorrigirUrl { get; set; } = "https://www.openstreetmap.org/fixthemap";

    /// <summary>Origem liberada para imagens na política de segurança das páginas.</summary>
    public string Origem => Uri.TryCreate(Url.Replace("{s}.", ""), UriKind.Absolute, out var u) ? $"{u.Scheme}://{(Url.Contains("{s}.") ? "*." : "")}{u.Authority}" : "";
}

/// <summary>
/// Celular do entregador e link do cliente precisam de um endereço na internet, com HTTPS. Uma porta separada
/// atende só essas páginas: publicar essa porta não expõe caixa, estoque nem financeiro.
/// </summary>
public sealed class PublicoOpcoes
{
    public const string Secao = "Publico";
    /// <summary>Endereço que o cliente e o entregador usam, como https://entregas.minhaloja.com.br. Vazio usa o da própria página.</summary>
    public string? Url { get; set; }
    public int Porta { get; set; } = 8081;
    /// <summary>Ligue só quando a porta da equipe é alcançada apenas pelo proxy: ele passa a informar o endereço e o HTTPS de quem acessa.</summary>
    public bool EquipeAtrasDeProxy { get; set; }

    public string Base(HttpRequest r) => string.IsNullOrWhiteSpace(Url) ? $"{r.Scheme}://{r.Host}" : Url.TrimEnd('/');
}

public static class Publico
{
    private static readonly string[] Paginas = ["/Entregador", "/Rastreio", "/rastreador", "/Entrar", "/Erro", "/Privacidade", "/css", "/js", "/fontes", "/leaflet", "/icone.svg"];

    public static bool PortaPublica(this HttpContext http) => http.Connection.LocalPort == http.RequestServices.GetRequiredService<PublicoOpcoes>().Porta;

    /// <summary>O endereço que o proxy informa só é aceito onde há um proxy: na porta pública e, em servidor com domínio, na da equipe.</summary>
    public static void UsePortaPublica(this WebApplication app)
    {
        var encaminhados = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, ForwardLimit = 1 };
        encaminhados.KnownIPNetworks.Clear();
        encaminhados.KnownProxies.Clear();
        var equipe = app.Services.GetRequiredService<PublicoOpcoes>().EquipeAtrasDeProxy;
        app.UseWhen(http => equipe || http.PortaPublica(), a => a.UseForwardedHeaders(encaminhados));
    }

    public static void UsePaginasPublicas(this WebApplication app) => app.Use((http, proximo) =>
    {
        if (!http.PortaPublica() || Array.Exists(Paginas, p => http.Request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase))) return proximo(http);
        if (http.Request.Path == "/") http.Response.Redirect("/Entregador"); else http.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    });

    /// <summary>Recebe a posição do aplicativo OwnTracks e repassa à API, que confere a chave.</summary>
    public static void MapRastreador(this WebApplication app) => app.MapPost("/rastreador", async (HttpContext http, ICashFoodApi api, CancellationToken ct) =>
    {
        http.Features.Get<IStatusCodePagesFeature>()?.Enabled = false;
        if (http.Request.ContentLength is not (> 0 and <= 8192)) return Results.BadRequest();
        if (http.Request.Headers.Authorization.ToString() is not { Length: > 0 } credencial) return Results.Unauthorized();
        try
        {
            using var mensagem = await JsonDocument.ParseAsync(http.Request.Body, cancellationToken: ct);
            await api.RepassarRastreadorAsync(credencial, mensagem.RootElement, ct);
            // O aplicativo espera uma lista de mensagens; vazia significa recebido.
            return Results.Json(Array.Empty<object>());
        }
        catch (SessaoExpiradaException) { return Results.Unauthorized(); }
        catch (ApiException e) { return e.Erro.Tipo == TipoErro.NaoAutorizado ? Results.Unauthorized() : Results.BadRequest(); }
        catch (JsonException) { return Results.BadRequest(); }
    }).AllowAnonymous();
}
