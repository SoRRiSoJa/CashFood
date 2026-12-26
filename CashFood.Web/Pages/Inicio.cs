using System.Security.Claims;
using CashFood.Application.Relatorios;
using CashFood.Application.Seguranca;
using CashFood.Domain.Comum;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CashFood.Web.Pages;

public sealed class InicioModel(ICashFoodApi api) : PaginaBase(api)
{
    public Painel Painel { get; private set; } = null!;
    [BindProperty(SupportsGet = true)] public PeriodoPainel Periodo { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!Gerencia) return Redirect("/Salao");
        Painel = await Api.PainelAsync(Enum.IsDefined(Periodo) ? Periodo : PeriodoPainel.HOJE, ct);
        return Page();
    }
}

public sealed class EntrarModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty] public string Login { get; set; } = "";
    [BindProperty] public string Senha { get; set; } = "";
    [BindProperty(SupportsGet = true)] public string? Volta { get; set; }

    public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? Redirect("/") : Page();

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var sessao = await Tentar(Api.EntrarAsync(new Entrar(Login ?? "", Senha ?? ""), ct));
        if (!Aceitar(sessao)) return Page();
        var s = sessao.Valor;
        // O endereço da internet é só do entregador; a resposta não revela que a senha da equipe estava certa.
        if (HttpContext.PortaPublica() && s.Nivel != NivelAcesso.ENTREGADOR) { ModelState.AddModelError("", "Login ou senha incorretos."); return Page(); }
        var identidade = new ClaimsIdentity([new("sub", s.UsuarioId.ToString()), new(ClaimTypes.Name, s.Login), new(ClaimTypes.Role, s.Nivel.ToString()), new("token", s.Token)], "Cookies");
        await HttpContext.SignInAsync(new ClaimsPrincipal(identidade), new AuthenticationProperties { ExpiresUtc = s.ExpiraEm });
        return LocalRedirect(s.Nivel == NivelAcesso.ENTREGADOR ? "/Entregador" : Url.IsLocalUrl(Volta) ? Volta : "/");
    }

    public async Task<IActionResult> OnPostSairAsync()
    {
        await HttpContext.SignOutAsync();
        return Redirect("/Entrar");
    }
}

[IgnoreAntiforgeryToken, ResponseCache(NoStore = true)]
public sealed class ErroModel : PageModel
{
    public string Titulo { get; private set; } = "";
    public string Detalhe { get; private set; } = "";

    public void OnGet(int? codigo) => Preparar(codigo);
    public void OnPost(int? codigo) => Preparar(codigo);

    private void Preparar(int? codigo)
    {
        (Titulo, Detalhe) = HttpContext.Features.Get<IExceptionHandlerFeature>()?.Error switch
        {
            ApiException e => ("Não foi possível abrir esta página", e.Erro.Mensagem),
            HttpRequestException or TimeoutException or Polly.ExecutionRejectedException => ("O servidor não respondeu", "A API do CashFood está fora do ar ou reiniciando. Aguarde alguns segundos e recarregue."),
            not null => ("Algo deu errado", "O erro foi registrado. Volte e tente de novo."),
            null when codigo == 404 => ("Página não encontrada", "O endereço não existe ou o registro foi removido."),
            null when codigo == 429 => ("Muitas tentativas", "Aguarde um minuto e tente de novo."),
            null when codigo == 400 => ("O formulário expirou", "Recarregue a página e envie de novo."),
            _ => ("Acesso não permitido", "Seu nível de acesso não inclui esta página. Fale com o administrador.")
        };
    }
}

/// <summary>Dados para os scripts das páginas.</summary>
public sealed class ApoioModel(ICashFoodApi api) : PaginaBase(api)
{
    public async Task<IActionResult> OnGetCidadesAsync(string uf, CancellationToken ct) =>
        new JsonResult(await Api.CidadesAsync(uf, ct));

    public async Task<IActionResult> OnGetComboAsync(long id, CancellationToken ct) => new JsonResult(await Api.ComboAsync(id, ct));
}
