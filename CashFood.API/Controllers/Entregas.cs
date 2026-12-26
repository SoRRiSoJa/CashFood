using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Serialization;
using CashFood.API.Comum;
using CashFood.Application.Comum;
using CashFood.Application.Entregas;
using CashFood.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.API.Controllers;

/// <summary>RF_F22 a RF_F24: pedidos para entrega, do lançamento à porta do cliente.</summary>
public sealed class EntregasController(ISender m) : ApiController(m)
{
    /// <summary>Loja, pedidos em andamento e entregadores em turno com a última posição.</summary>
    [HttpGet("mapa")] public Task<ActionResult<MapaEntregas>> Mapa(CancellationToken ct) => Enviar(new ObterMapaEntregas(), ct);
    [HttpGet] public Task<ActionResult<Pagina<EntregaResumo>>> Listar(DateOnly de, DateOnly ate, StatusEntrega? status, long? entregadorId, string? busca, CancellationToken ct, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarEntregas(new FiltroEntrega(de, ate, status, entregadorId, busca), Pagina(pagina, tamanho)), ct);
    [HttpGet("{id:long}")] public Task<ActionResult<EntregaDetalhe>> Obter(long id, CancellationToken ct) => Enviar(new ObterEntrega(id), ct);

    /// <summary>Último endereço usado por um telefone, ou 204 quando ele é novo.</summary>
    [HttpGet("destinatario")] public Task<ActionResult<Destinatario?>> Destinatario(string telefone, CancellationToken ct) => Enviar(new BuscarDestinatario(telefone), ct);
    [HttpGet("cep/{cep}")] public Task<ActionResult<EnderecoCep?>> Cep(string cep, CancellationToken ct) => Enviar(new BuscarCep(cep), ct);
    [HttpGet("cotacao")] public Task<ActionResult<Cotacao>> Cotar(decimal latitude, decimal longitude, CancellationToken ct) => Enviar(new CotarEntrega(latitude, longitude), ct);
    [HttpGet("area")] public Task<ActionResult<AreaEntrega>> Area(CancellationToken ct) => Enviar(new ObterAreaEntrega(), ct);
    [HttpPut("area"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> SalvarArea(AreaEntrega area, CancellationToken ct) => Enviar(new SalvarAreaEntrega(area), ct);

    [HttpPost] public Task<ActionResult<long>> Criar(CriarEntrega c, CancellationToken ct) => Enviar(c, ct);
    [HttpPut("{id:long}")] public Task<ActionResult<Nada>> Alterar(long id, AlterarEntrega c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPut("{id:long}/pronta")] public Task<ActionResult<Nada>> Pronta(long id, [FromBody] bool pronta, CancellationToken ct) => Enviar(new MarcarPronta(id, pronta), ct);
    [HttpPost("saidas")] public Task<ActionResult<Nada>> Despachar(DespacharEntregas c, CancellationToken ct) => Enviar(c, ct);
    [HttpPost("{id:long}/desfazer-saida")] public Task<ActionResult<Nada>> DesfazerSaida(long id, CancellationToken ct) => Enviar(new DesfazerSaida(id), ct);
    [HttpPost("{id:long}/entregue")] public Task<ActionResult<Nada>> Entregue(long id, ConfirmarEntrega c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPost("{id:long}/nao-entregue")] public Task<ActionResult<Nada>> NaoEntregue(long id, RegistrarNaoEntregue c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPost("{id:long}/reenviar")] public Task<ActionResult<Nada>> Reenviar(long id, CancellationToken ct) => Enviar(new ReenviarEntrega(id), ct);
    [HttpPost("{id:long}/cancelar")] public Task<ActionResult<Nada>> Cancelar(long id, CancelarEntrega c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
}

/// <summary>Cadastro, turno e acerto dos entregadores.</summary>
public sealed class EntregadoresController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<IReadOnlyList<EntregadorDto>>> Listar(CancellationToken ct) => Enviar(new ListarEntregadores(), ct);
    [HttpPost, Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> Criar(SalvarEntregador c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> Alterar(long id, SalvarEntregador c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpPost("{id:long}/turno")] public Task<ActionResult<Nada>> Iniciar(long id, CancellationToken ct) => Enviar(new IniciarTurno(id), ct);
    [HttpDelete("{id:long}/turno")] public Task<ActionResult<Nada>> Encerrar(long id, CancellationToken ct) => Enviar(new EncerrarTurno(id), ct);
    [HttpGet("{id:long}/acerto")] public Task<ActionResult<AcertoPendente>> Acerto(long id, CancellationToken ct) => Enviar(new ObterAcerto(id), ct);
    [HttpPost("{id:long}/acerto"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<AcertoFeito>> Acertar(long id, FecharAcerto c, CancellationToken ct) => Enviar(c with { EntregadorId = id }, ct);
}

/// <summary>Celular do entregador. Tudo aqui vale só para quem está autenticado: o entregador nunca informa o próprio id.</summary>
[Route("api/v1/entregador"), Authorize(Roles = Perfis.Entregador)]
public sealed class EntregadorController(ISender m) : ControladorBase(m)
{
    [HttpGet] public Task<ActionResult<PainelEntregador>> Painel(CancellationToken ct) => Enviar(new ObterPainelEntregador(), ct);
    [HttpPost("aviso")] public Task<ActionResult<Nada>> Aviso(CancellationToken ct) => Enviar(new ConfirmarAvisoLocalizacao(), ct);
    [HttpPost("turno")] public Task<ActionResult<Nada>> Iniciar(CancellationToken ct) => Enviar(new IniciarTurno(), ct);
    [HttpDelete("turno")] public Task<ActionResult<Nada>> Encerrar(CancellationToken ct) => Enviar(new EncerrarTurno(), ct);
    /// <summary>Leituras do GPS, da mais antiga para a mais nova. Responde se o turno continua aberto.</summary>
    [HttpPost("posicoes")] public Task<ActionResult<bool>> Posicoes(IReadOnlyList<LeituraGps> leituras, CancellationToken ct) => Enviar(new RegistrarPosicoes(leituras), ct);
    [HttpPost("entregas/{id:long}/entregue")] public Task<ActionResult<Nada>> Entregue(long id, ConfirmarEntrega c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPost("entregas/{id:long}/nao-entregue")] public Task<ActionResult<Nada>> NaoEntregue(long id, RegistrarNaoEntregue c, CancellationToken ct) => Enviar(c with { VendaId = id }, ct);
    [HttpPost("rastreador")] public Task<ActionResult<ChaveRastreador>> Rastreador(CancellationToken ct) => Enviar(new GerarRastreador(), ct);
}

/// <summary>Mensagem do OwnTracks em modo HTTP. Só o tipo location interessa.</summary>
public sealed record MensagemOwnTracks([property: JsonPropertyName("_type")] string? Tipo, [property: JsonPropertyName("lat")] decimal? Latitude, [property: JsonPropertyName("lon")] decimal? Longitude,
    [property: JsonPropertyName("tst")] long? Segundos, [property: JsonPropertyName("acc")] decimal? Precisao, [property: JsonPropertyName("vel")] decimal? Velocidade);

/// <summary>Sem login: o endereço aleatório do pedido e a chave do rastreador fazem o papel da senha.</summary>
[Route("api/v1/rastreio"), AllowAnonymous]
public sealed class RastreioController(ISender m) : ControladorBase(m)
{
    [HttpGet("{token:guid}")] public Task<ActionResult<Rastreio>> Obter(Guid token, CancellationToken ct) => Enviar(new ObterRastreio(token), ct);
    [HttpPost("{token:guid}/avaliacao")] public Task<ActionResult<Nada>> Avaliar(Guid token, AvaliarEntrega c, CancellationToken ct) => Enviar(c with { Token = token }, ct);

    /// <summary>Recebe a posição do OwnTracks, com o id do entregador e a chave em Basic.</summary>
    [HttpPost("rastreador")]
    public async Task<ActionResult<bool>> Rastreador(MensagemOwnTracks mensagem, CancellationToken ct)
    {
        if (Credencial(Request.Headers.Authorization) is not { } c) return Unauthorized();
        var leitura = mensagem is { Tipo: "location", Latitude: { } lat, Longitude: { } lon, Segundos: { } s } && Math.Abs(s) < 100_000_000_000
            ? new LeituraGps(lat, lon, (int)Math.Clamp(mensagem.Precisao ?? 0, 0, 100_000), mensagem.Velocidade is >= 0 and <= 400 and var v ? (int)v : null, DateTimeOffset.FromUnixTimeSeconds(s).UtcDateTime)
            : null;
        return await Enviar(new RegistrarRastreador(c.Id, c.Chave, leitura), ct);
    }

    private static (long Id, string Chave)? Credencial(string? cabecalho)
    {
        if (!AuthenticationHeaderValue.TryParse(cabecalho, out var a) || a is not { Scheme: "Basic", Parameter: { } p }) return null;
        try
        {
            var partes = Encoding.UTF8.GetString(Convert.FromBase64String(p)).Split(':', 2);
            return partes.Length == 2 && long.TryParse(partes[0], out var id) ? (id, partes[1]) : null;
        }
        catch (FormatException) { return null; }
    }
}
