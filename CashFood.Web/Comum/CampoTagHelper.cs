using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace CashFood.Web.Comum;

/// <summary>Rótulo, controle, ajuda e erro de um campo. O tipo do controle sai do tipo da propriedade.</summary>
[HtmlTargetElement("campo", TagStructure = TagStructure.WithoutEndTag)]
public sealed class CampoTagHelper : TagHelper
{
    [HtmlAttributeName("asp-for")] public ModelExpression For { get; set; } = null!;
    public string Rotulo { get; set; } = "";
    public string? Ajuda { get; set; }
    public string? Tipo { get; set; }
    public int Linhas { get; set; }
    public bool Obrigatorio { get; set; }
    public string? Vazio { get; set; }
    /// <summary>Classe do contêiner: "largo" ocupa a linha inteira, "curto" metade de uma coluna.</summary>
    public string? Classe { get; set; }
    public IEnumerable<SelectListItem>? Opcoes { get; set; }
    /// <summary>Atributos extras do controle (data-*, maxlength...).</summary>
    [HtmlAttributeName(DictionaryAttributePrefix = "ctl-")] public Dictionary<string, string> Extras { get; set; } = [];
    [ViewContext, HtmlAttributeNotBound] public ViewContext Contexto { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var nome = Contexto.ViewData.TemplateInfo.GetFullHtmlFieldName(For.Name);
        var id = TagBuilder.CreateSanitizedId(nome, "_");
        var tipo = Nullable.GetUnderlyingType(For.ModelExplorer.ModelType) ?? For.ModelExplorer.ModelType;
        Contexto.ViewData.ModelState.TryGetValue(nome, out var estado);
        var erro = estado?.Errors.FirstOrDefault()?.ErrorMessage;
        // Depois de um envio recusado, mostra o que a pessoa digitou.
        var valor = Tipo == "password" ? "" : estado?.AttemptedValue ?? Formatar(For.Model);

        var descricao = (erro is not null ? $"{id}-erro " : "") + (Ajuda is not null ? $"{id}-ajuda" : "");
        var comuns = $"id=\"{id}\" name=\"{E(nome)}\"{(Obrigatorio ? " required" : "")}{(erro is not null ? " aria-invalid=\"true\"" : "")}"
            + (descricao.Length > 0 ? $" aria-describedby=\"{descricao.Trim()}\"" : "") + string.Concat(Extras.Select(x => $" {x.Key}=\"{E(x.Value)}\""));

        var html = new StringBuilder();
        if (tipo == typeof(bool))
        {
            var marcado = valor.StartsWith("true", StringComparison.OrdinalIgnoreCase);
            html.Append($"<label class=\"marcar\"><input type=\"checkbox\" value=\"true\" {comuns}{(marcado ? " checked" : "")}><span>{E(Rotulo)}</span></label>")
                .Append($"<input type=\"hidden\" name=\"{E(nome)}\" value=\"false\">");
        }
        else
        {
            html.Append($"<label for=\"{id}\">{E(Rotulo)}{(Obrigatorio ? "" : " <span class=\"opcional\">opcional</span>")}</label>");
            if (Opcoes is not null)
            {
                html.Append($"<select {comuns}>");
                if (Vazio is not null) html.Append($"<option value=\"\">{E(Vazio)}</option>");
                foreach (var o in Opcoes) html.Append($"<option value=\"{E(o.Value)}\"{(o.Value == valor ? " selected" : "")}>{E(o.Text)}</option>");
                html.Append("</select>");
            }
            else if (Linhas > 0) html.Append($"<textarea rows=\"{Linhas}\" {comuns}>\n{E(valor)}</textarea>");
            else
            {
                var (input, extra) = tipo switch
                {
                    _ when Tipo is not null => (Tipo, ""),
                    _ when tipo == typeof(decimal) => ("text", " inputmode=\"decimal\" autocomplete=\"off\""),
                    _ when tipo == typeof(int) || tipo == typeof(long) => ("number", " min=\"0\""),
                    _ when tipo == typeof(DateOnly) => ("date", ""),
                    _ => ("text", "")
                };
                html.Append($"<input type=\"{input}\"{extra} value=\"{E(valor)}\" {comuns}>");
            }
        }
        if (Ajuda is not null) html.Append($"<small id=\"{id}-ajuda\">{E(Ajuda)}</small>");
        if (erro is not null) html.Append($"<small class=\"erro\" id=\"{id}-erro\">{E(erro)}</small>");

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", $"campo {Classe}".Trim());
        output.Content.SetHtmlContent(html.ToString());
    }

    private static string Formatar(object? valor) => valor switch
    {
        null => "",
        decimal d => d.ToString("0.######", Formatos.Br),
        DateOnly d => d == default ? "" : d.ToString("yyyy-MM-dd"),
        _ => valor.ToString() ?? ""
    };

    private static string E(string? texto) => WebUtility.HtmlEncode(texto ?? "");
}
