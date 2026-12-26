using CashFood.API.Comum;
using CashFood.Application.Privacidade;
using CashFood.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.API.Controllers;

/// <summary>RF_F44 e RF_F45: aviso de privacidade e pedidos dos titulares (LGPD).</summary>
[Route("api/v1/privacidade"), Authorize(Roles = Perfis.Gerencia)]
public sealed class PrivacidadeController(ISender m) : ApiController(m)
{
    /// <summary>Quem responde pelos dados e como falar com a casa. Público.</summary>
    [HttpGet("aviso"), AllowAnonymous] public Task<ActionResult<AvisoPrivacidade>> Aviso(CancellationToken ct) => Enviar(new ObterAvisoPrivacidade(), ct);
    [HttpGet] public Task<ActionResult<PainelPrivacidade>> Painel(CancellationToken ct) => Enviar(new ObterPainelPrivacidade(), ct);
    /// <summary>Tudo o que a casa guarda sobre a pessoa. Fica registrado quem exportou.</summary>
    [HttpPost("pessoas/{id:long}/exportacao")] public Task<ActionResult<DadosTitular>> Exportar(long id, CancellationToken ct) => Enviar(new ExportarDadosTitular(id), ct);
    /// <summary>Apaga o que identifica o cliente. Não tem volta.</summary>
    [HttpPost("pessoas/{id:long}/eliminacao")] public Task<ActionResult<Nada>> Eliminar(long id, CancellationToken ct) => Enviar(new EliminarDadosTitular(id), ct);
    [HttpPost("clientes-inativos/eliminacao")] public Task<ActionResult<int>> EliminarInativos(CancellationToken ct) => Enviar(new EliminarClientesInativos(), ct);
}
