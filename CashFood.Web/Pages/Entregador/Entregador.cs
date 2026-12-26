using System.Text;
using System.Text.Json;
using CashFood.Application.Entregas;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.Web.Pages;

/// <summary>Leitura do celular. A idade em segundos substitui o horário, porque o relógio do celular pode estar errado.</summary>
public sealed record LeituraCelular(decimal Latitude, decimal Longitude, double Precisao, double? Velocidade, double Idade);

/// <summary>Tela que o entregador usa no celular: turno, pedidos em rota e envio da posição.</summary>
[ResponseCache(NoStore = true)]
public sealed class EntregadorModel(ICashFoodApi api, PublicoOpcoes publico) : PaginaBase(api)
{
    public PainelEntregador Painel { get; private set; } = null!;
    /// <summary>Configuração do aplicativo de localização, mostrada uma única vez depois de gerada.</summary>
    public (string Endereco, string Usuario, string Chave, string Link)? Aplicativo { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Painel = await Api.MeuPainelAsync(ct);
        if (TempData["Rastreador"] is string t && t.Split(':', 2) is [var id, var chave])
        {
            var endereco = $"{publico.Base(Request)}/rastreador";
            var config = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
            {
                ["_type"] = "configuration", ["mode"] = 3, ["url"] = endereco, ["auth"] = true, ["username"] = id, ["password"] = chave, ["deviceId"] = "celular", ["tid"] = "cf",
                // Modo de movimento: uma leitura a cada 15 segundos ou 30 metros.
                ["monitoring"] = 2, ["moveModeLocatorInterval"] = 15, ["locatorInterval"] = 15, ["locatorDisplacement"] = 30
            });
            Aplicativo = (endereco, id, chave, $"owntracks:///config?inline={Uri.EscapeDataString(Convert.ToBase64String(config))}");
        }
    }

    private async Task<IActionResult> AcaoAsync(Task acao, string sucesso) => Concluir(await Tentar(acao), sucesso, "/Entregador");

    public Task<IActionResult> OnPostAvisoAsync(CancellationToken ct) => AcaoAsync(Api.ConfirmarAvisoAsync(ct), "Tudo certo. Inicie o turno quando quiser.");
    public Task<IActionResult> OnPostIniciarAsync(CancellationToken ct) => AcaoAsync(Api.IniciarMeuTurnoAsync(ct), "Turno iniciado. A loja vê sua posição até você encerrar.");
    public Task<IActionResult> OnPostEncerrarAsync(CancellationToken ct) => AcaoAsync(Api.EncerrarMeuTurnoAsync(ct), "Turno encerrado. Sua posição não é mais enviada.");
    public Task<IActionResult> OnPostEntregueAsync(long id, string? codigo, CancellationToken ct) => AcaoAsync(Api.ConfirmarMinhaEntregaAsync(id, new ConfirmarEntrega(id, codigo), ct), $"Pedido {id} entregue.");
    public Task<IActionResult> OnPostNaoEntregueAsync(long id, string motivo, CancellationToken ct) =>
        AcaoAsync(Api.MinhaNaoEntregueAsync(id, new RegistrarNaoEntregue(id, motivo ?? ""), ct), $"Pedido {id} volta para a loja.");

    public async Task<IActionResult> OnPostRastreadorAsync(CancellationToken ct)
    {
        var chave = await Tentar(Api.GerarMeuRastreadorAsync(ct));
        if (chave.Sucesso) TempData["Rastreador"] = $"{chave.Valor.EntregadorId}:{chave.Valor.Chave}";
        return Concluir(chave, "Aplicativo liberado. Conclua a configuração abaixo.", "/Entregador");
    }

    public async Task<IActionResult> OnPostPosicoesAsync([FromBody] List<LeituraCelular>? leituras, CancellationToken ct)
    {
        if (leituras is not { Count: > 0 and <= 500 }) return BadRequest();
        var agora = DateTime.UtcNow;
        var ativo = await Tentar(Api.EnviarPosicoesAsync([.. leituras.Where(l => l.Idade is >= 0 and < 86_400).Select(l => new LeituraGps(Math.Round(l.Latitude, 6), Math.Round(l.Longitude, 6),
            (int)Math.Clamp(l.Precisao, 0, 100_000), l.Velocidade is >= 0 and < 100 and var v ? (int)Math.Round(v * 3.6) : null, agora.AddSeconds(-l.Idade)))], ct));
        return ativo.Sucesso ? new JsonResult(new { ativo = ativo.Valor }) : StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
}
