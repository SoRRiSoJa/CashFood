using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Html;

namespace CashFood.Web.Comum;

/// <summary>Mesa vista de cima: o formato segue a capacidade e as cadeiras ocupadas seguem o número de pessoas.</summary>
public static class DesenhoMesa
{
    public static IHtmlContent Svg(int numero, int capacidade, int pessoas)
    {
        var lugares = Math.Clamp(capacidade, 1, 12);
        // Até 2 lugares: redonda. Até 4: quadrada, um por lado. Acima: retangular, lugares nos lados longos.
        var redonda = lugares <= 2;
        var colunas = (int)Math.Ceiling(lugares / 2m);
        var largura = lugares <= 4 ? 64 : 24 + colunas * 32;
        const int altura = 64, margem = 18;
        var (w, h) = (largura + margem * 2, altura + margem * 2);

        var sb = new StringBuilder($"<svg viewBox=\"0 0 {w} {h}\" width=\"{w}\" height=\"{h}\" aria-hidden=\"true\">");
        for (var i = 0; i < lugares; i++)
        {
            decimal cx, cy;
            var vertical = false;
            if (lugares <= 4)
            {
                (cx, cy, vertical) = i switch
                {
                    0 => (w / 2m, 9m, false),
                    1 => (w / 2m, h - 9m, false),
                    2 => (9m, h / 2m, true),
                    _ => (w - 9m, h / 2m, true)
                };
            }
            else
            {
                cx = margem + largura * (i / 2 + 0.5m) / colunas;
                cy = i % 2 == 0 ? 9 : h - 9;
            }
            var (cw, ch) = vertical ? (10, 24) : (24, 10);
            sb.Append(CultureInfo.InvariantCulture, $"<rect class=\"cadeira{(i < pessoas ? " cheia" : "")}\" x=\"{cx - cw / 2m:0.#}\" y=\"{cy - ch / 2m:0.#}\" width=\"{cw}\" height=\"{ch}\" rx=\"5\"/>");
        }
        sb.Append(redonda
            ? $"<circle class=\"tampo\" cx=\"{w / 2}\" cy=\"{h / 2}\" r=\"32\"/>"
            : $"<rect class=\"tampo\" x=\"{margem}\" y=\"{margem}\" width=\"{largura}\" height=\"{altura}\" rx=\"10\"/>");
        sb.Append($"<text x=\"{w / 2}\" y=\"{h / 2 + 9}\" text-anchor=\"middle\">{numero}</text></svg>");
        return new HtmlString(sb.ToString());
    }
}
