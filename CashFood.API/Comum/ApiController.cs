using CashFood.Application.Comum;
using CashFood.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.API.Comum;

public static class Perfis
{
    public const string Gerencia = "GERENTE,ADMINISTRADOR";
    public const string Administracao = "ADMINISTRADOR";
    /// <summary>Quem trabalha na loja. O entregador fica de fora: só alcança as próprias entregas.</summary>
    public const string Equipe = "ATENDENTE,GERENTE,ADMINISTRADOR";
    public const string Entregador = "ENTREGADOR";
}

/// <summary>Base dos controllers da equipe. Todo endpoint novo nasce fechado para o entregador.</summary>
[Authorize(Roles = Perfis.Equipe)]
public abstract class ApiController(ISender mediator) : ControladorBase(mediator);

[ApiController, Route("api/v1/[controller]"), Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
public abstract class ControladorBase(ISender mediator) : ControllerBase
{
    /// <summary>Executa a requisição e traduz o Resultado para HTTP.</summary>
    protected async Task<ActionResult<T>> Enviar<T>(IRequest<Resultado<T>> requisicao, CancellationToken ct)
    {
        var resultado = await mediator.Send(requisicao, ct);
        if (!resultado.Sucesso) return Falha(resultado.Erro!);
        return typeof(T) == typeof(Nada) ? NoContent() : Ok(resultado.Valor);
    }

    protected ObjectResult Falha(Erro erro)
    {
        var status = erro.Tipo switch
        {
            TipoErro.Validacao => StatusCodes.Status400BadRequest,
            TipoErro.NaoEncontrado => StatusCodes.Status404NotFound,
            TipoErro.Conflito => StatusCodes.Status409Conflict,
            TipoErro.NaoAutorizado => erro.Codigo == "credenciais_invalidas" ? StatusCodes.Status401Unauthorized : StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status422UnprocessableEntity
        };
        var problema = new ProblemDetails { Status = status, Title = erro.Mensagem, Type = $"urn:cashfood:{erro.Codigo}" };
        if (erro.Campos is not null) problema.Extensions["campos"] = erro.Campos;
        return StatusCode(status, problema);
    }

    protected static Paginacao Pagina(int pagina, int tamanho) => new(pagina, tamanho);
}
