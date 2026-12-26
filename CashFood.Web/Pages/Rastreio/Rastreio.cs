using CashFood.Application.Entregas;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.Web.Pages;

/// <summary>Página que o cliente abre pelo link, sem login. O endereço aleatório é a senha.</summary>
[ResponseCache(NoStore = true)]
public sealed class RastreioModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public Guid Token { get; set; }
    public Rastreio Pedido { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct) => Pedido = await Api.RastreioAsync(Token, ct);

    public async Task<IActionResult> OnPostAsync(int nota, string? comentario, CancellationToken ct) =>
        Concluir(await Tentar(Api.AvaliarEntregaAsync(Token, new AvaliarEntrega(Token, nota, comentario), ct)), "Obrigado pela avaliação!", $"/Rastreio/{Token}");
}
