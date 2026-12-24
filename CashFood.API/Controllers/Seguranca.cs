using CashFood.Application.Seguranca;
using CashFood.API.Comum;
using CashFood.Application.Comum;
using CashFood.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CashFood.API.Controllers;

public sealed class AuthController(ISender m) : ApiController(m)
{
    /// <summary>Autentica e devolve o token JWT.</summary>
    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("login")]
    public Task<ActionResult<SessaoDto>> Login(Entrar c, CancellationToken ct) => Enviar(c, ct);
}

[Authorize(Roles = Perfis.Administracao)]
public sealed class UsuariosController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<IReadOnlyList<UsuarioDto>>> Listar(CancellationToken ct) => Enviar(new ListarUsuarios(), ct);
    [HttpPost] public Task<ActionResult<long>> Criar(SalvarUsuario c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("{id:long}")] public Task<ActionResult<long>> Alterar(long id, SalvarUsuario c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
}
