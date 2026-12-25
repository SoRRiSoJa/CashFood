using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Html;

namespace CashFood.Web.Comum;

/// <param name="Referencia">Valor habitual, desenhado como um traço sobre a barra.</param>
public sealed record Barra(string Rotulo, decimal Valor, string Dica, bool Destaque = false, decimal? Referencia = null);

/// <summary>Gráficos em SVG gerados no servidor. Cada barra tem área de toque maior que ela e dica no foco e no passar do mouse.</summary>
public static class Graficos
{
    private const int Largura = 760, Altura = 240, Topo = 24, Base = 206, Esquerda = 58;
    /// <summary>Para gráficos que ocupam meia página: o texto não encolhe junto com o desenho.</summary>
    public const int Meia = 500;

    public static IHtmlContent Barras(string nome, IReadOnlyList<Barra> dados, int larguraTotal = Largura)
    {
        var (maximo, passo) = Escala(dados.Count == 0 ? 0 : dados.Max(b => Math.Max(b.Valor, b.Referencia ?? 0)));
        var sb = Abrir(nome, larguraTotal);
        for (decimal v = 0; v <= maximo; v += passo) Grade(sb, v, Y(v, maximo), larguraTotal);
        var vao = (decimal)(larguraTotal - Esquerda) / Math.Max(dados.Count, 1);
        var largura = Math.Min(vao - 4, 34);
        var cadaRotulo = (int)Math.Ceiling(dados.Count * 50m / (larguraTotal - Esquerda));
        for (var i = 0; i < dados.Count; i++)
        {
            var b = dados[i];
            var x = Esquerda + vao * i;
            var y = Y(b.Valor, maximo);
            sb.Append(CultureInfo.InvariantCulture, $"<g class=\"barra{(b.Destaque ? " destaque" : "")}\" tabindex=\"0\" data-dica=\"{E(b.Dica)}\" role=\"img\" aria-label=\"{E(b.Dica)}\"><rect class=\"toque\" x=\"{x:0.#}\" y=\"{Topo}\" width=\"{vao:0.#}\" height=\"{Base - Topo}\"/>");
            if (b.Valor > 0) sb.Append(CultureInfo.InvariantCulture, $"<path d=\"{Coluna(x + (vao - largura) / 2, y, largura, Base)}\"/>");
            if (b.Referencia is > 0 and var habitual)
                sb.Append(CultureInfo.InvariantCulture, $"<line class=\"habitual\" x1=\"{x + 2:0.#}\" x2=\"{x + vao - 2:0.#}\" y1=\"{Y(habitual, maximo):0.#}\" y2=\"{Y(habitual, maximo):0.#}\"/>");
            sb.Append("</g>");
            if (i % cadaRotulo == 0) sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{x + vao / 2:0.#}\" y=\"{Base + 20}\" text-anchor=\"middle\">{E(b.Rotulo)}</text>");
        }
        return Fechar(sb);
    }

    /// <summary>Entradas acima e saídas abaixo da linha do zero, na mesma escala.</summary>
    public static IHtmlContent EntradasSaidas(string nome, IReadOnlyList<(string Rotulo, decimal Entrada, decimal Saida, string Dica)> dados)
    {
        var (maximo, passo) = Escala(dados.Count == 0 ? 0 : dados.Max(d => Math.Max(d.Entrada, d.Saida)));
        const decimal meio = (Topo + Base) / 2m, metade = (Base - Topo) / 2m;
        var sb = Abrir(nome);
        for (decimal v = 0; v <= maximo; v += passo)
        {
            Grade(sb, v, meio - v / maximo * metade);
            if (v > 0) Grade(sb, -v, meio + v / maximo * metade);
        }
        var vao = (decimal)(Largura - Esquerda) / Math.Max(dados.Count, 1);
        var largura = Math.Max(Math.Min(vao - 2, 22), 1.5m);
        var cada = (int)Math.Ceiling(dados.Count / 12m);
        for (var i = 0; i < dados.Count; i++)
        {
            var (rotulo, entrada, saida, dica) = dados[i];
            var x = Esquerda + vao * i;
            sb.Append(CultureInfo.InvariantCulture, $"<g class=\"barra\" tabindex=\"0\" data-dica=\"{E(dica)}\" role=\"img\" aria-label=\"{E(dica)}\"><rect class=\"toque\" x=\"{x:0.#}\" y=\"{Topo}\" width=\"{vao:0.#}\" height=\"{Base - Topo}\"/>");
            if (entrada > 0) sb.Append(CultureInfo.InvariantCulture, $"<path class=\"entrada\" d=\"{Coluna(x + (vao - largura) / 2, meio - entrada / maximo * metade, largura, meio - 1)}\"/>");
            if (saida > 0) sb.Append(CultureInfo.InvariantCulture, $"<path class=\"saida\" d=\"{Coluna(x + (vao - largura) / 2, meio + saida / maximo * metade, largura, meio + 1)}\"/>");
            sb.Append("</g>");
            if (i % cada == 0) sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{x + vao / 2:0.#}\" y=\"{Base + 20}\" text-anchor=\"middle\">{E(rotulo)}</text>");
        }
        return Fechar(sb);
    }

    // Coluna com a ponta do dado arredondada e a base reta.
    private static string Coluna(decimal x, decimal ponta, decimal largura, decimal apoio)
    {
        var r = Math.Min(Math.Min(4, largura / 2), Math.Abs(apoio - ponta));
        var s = ponta < apoio ? r : -r;
        return string.Create(CultureInfo.InvariantCulture, $"M{x:0.##} {apoio:0.##}V{ponta + s:0.##}Q{x:0.##} {ponta:0.##} {x + r:0.##} {ponta:0.##}H{x + largura - r:0.##}Q{x + largura:0.##} {ponta:0.##} {x + largura:0.##} {ponta + s:0.##}V{apoio:0.##}Z");
    }

    private static decimal Y(decimal valor, decimal maximo) => Base - valor / maximo * (Base - Topo);

    private static (decimal Maximo, decimal Passo) Escala(decimal maior)
    {
        if (maior <= 0) return (4, 1);
        var bruto = (double)maior / 4;
        var potencia = Math.Pow(10, Math.Floor(Math.Log10(bruto)));
        var passo = (decimal)(new[] { 1, 2, 2.5, 5, 10 }.First(m => m * potencia >= bruto) * potencia);
        return (Math.Ceiling(maior / passo) * passo, passo);
    }

    private static StringBuilder Abrir(string nome, int largura = Largura) =>
        new($"<div class=\"quadro\"><svg class=\"grafico{(largura < Largura ? " meia" : "")}\" viewBox=\"0 0 {largura} {Altura}\" role=\"group\" aria-label=\"{E(nome)}\">");

    private static void Grade(StringBuilder sb, decimal valor, decimal y, int largura = Largura) => sb.Append(CultureInfo.InvariantCulture,
        $"<line x1=\"{Esquerda}\" x2=\"{largura}\" y1=\"{y:0.#}\" y2=\"{y:0.#}\"{(valor == 0 ? " class=\"zero\"" : "")}/><text x=\"{Esquerda - 8}\" y=\"{y + 4:0.#}\" text-anchor=\"end\">{valor.ToString(Math.Abs(valor) >= 1000 ? "0,.#' mil'" : "0.##", Formatos.Br)}</text>");

    private static HtmlString Fechar(StringBuilder sb) => new(sb.Append("</svg></div>").ToString());
    private static string E(string texto) => WebUtility.HtmlEncode(texto);
}
