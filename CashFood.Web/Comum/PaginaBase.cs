using CashFood.Domain.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CashFood.Web.Comum;

public abstract class PaginaBase(ICashFoodApi api) : PageModel
{
    protected ICashFoodApi Api { get; } = api;

    public bool Gerencia => User.IsInRole("GERENTE") || User.IsInRole("ADMINISTRADOR");

    protected void Avisar(string mensagem) => TempData["Aviso"] = mensagem;

    /// <summary>Para ações sem formulário a preservar: mostra o resultado e recarrega o destino.</summary>
    protected IActionResult Concluir<T>(Resultado<T> resultado, string sucesso, string destino)
    {
        TempData[resultado.Sucesso ? "Aviso" : "Erro"] = resultado.Sucesso ? sucesso : resultado.Erro!.Mensagem;
        return LocalRedirect(destino);
    }

    /// <summary>Para formulários: em falha, devolve falso e deixa os erros no resumo, sem perder o que foi digitado.</summary>
    protected bool Aceitar<T>(Resultado<T> resultado)
    {
        if (resultado.Sucesso) return true;
        var mensagens = resultado.Erro!.Campos?.Values.SelectMany(m => m).Distinct() ?? [resultado.Erro.Mensagem];
        foreach (var mensagem in mensagens) ModelState.AddModelError("", mensagem);
        return false;
    }

    protected static List<SelectListItem> Opcoes<T>(IEnumerable<T> itens, Func<T, object> valor, Func<T, string> texto) =>
        [.. itens.Select(i => new SelectListItem(texto(i), valor(i).ToString()))];

    public static List<SelectListItem> OpcoesEnum<T>(params T[] valores) where T : struct, Enum =>
        [.. (valores.Length > 0 ? valores : Enum.GetValues<T>()).Select(v => new SelectListItem(((Enum)(object)v).Rotulo(), v.ToString()))];

    protected static string Data(DateOnly? data) => data?.ToString("yyyy-MM-dd") ?? "";
}
