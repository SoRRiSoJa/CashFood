using System.Security.Claims;

namespace CashFood.Web.Comum;

public sealed record Aba(string Url, string Nome);

/// <summary>Uma área do menu. O menu mostra só as áreas; as páginas de cada uma aparecem como abas.</summary>
public sealed record Area(string Nome, string Icone, Aba[] Abas, string? Prefixo = null)
{
    public string Url => Abas[0].Url;
}

public static class Navegacao
{
    private static readonly Area
        Hoje = new("Hoje", "house", [new("/", "Hoje")]),
        Salao = new("Salão", "utensils", [new("/Salao", "Salão")]),
        Entregas = new("Entregas", "bike", [new("/Entregas", "Agora"), new("/Entregas/Entregadores", "Entregadores"), new("/Entregas/Historico", "Histórico"), new("/Entregas/Area", "Área e taxas")]),
        EntregasAtendente = Entregas with { Abas = Entregas.Abas[..3] },
        Caixa = new("Caixa", "wallet", [new("/Caixa", "Caixa")]),
        Clientes = new("Clientes", "users", [new("/Pessoas/clientes", "Clientes")]),
        Cozinha = new("Cozinha", "chef-hat", [new("/Cozinha/Fichas", "Fichas técnicas"), new("/Cozinha/Producao", "Produção"), new("/Cozinha/Combos", "Combos")], "/Cozinha"),
        Estoque = new("Estoque", "package", [new("/Produtos", "Produtos"), new("/Estoque", "Saldos"), new("/Estoque/Movimentos", "Movimentos"), new("/Notas", "Notas de entrada"), new("/Pessoas/fornecedores", "Fornecedores")]),
        Financeiro = new("Financeiro", "landmark", [new("/Financeiro/Pagar", "A pagar"), new("/Financeiro/Receber", "A receber"), new("/Financeiro/Conciliacao", "Conciliação")]),
        Relatorios = new("Relatórios", "chart-column", [new("/Relatorios/Faturamento", "Faturamento"), new("/Relatorios/Ranking", "Produtos"), new("/Relatorios/Entregas", "Entregas"), new("/Relatorios/Fluxo", "Fluxo de caixa"), new("/Relatorios/Clientes", "Clientes por bairro")]);

    // O que se define uma vez e quase não muda fica junto, fora do caminho do dia a dia.
    private static readonly Aba[] Ajustes =
    [
        new("/Cadastros/Mesas", "Mesas"), new("/Cadastros/Grupos", "Grupos e categorias"), new("/Financeiro/Meios", "Formas de pagamento"),
        new("/Financeiro/Contas", "Contas correntes"), new("/Pessoas/funcionarios", "Funcionários"), new("/DadosPessoais", "Privacidade")
    ];
    private static readonly Area
        AjustesGerente = new("Ajustes", "settings", Ajustes),
        AjustesAdministrador = new("Ajustes", "settings", [new("/Administracao/Parametros", "Estabelecimento"), new("/Administracao/Certificado", "Certificado"), new("/Administracao/Usuarios", "Usuários"), .. Ajustes]);

    public static (Area[] Principais, Area? Ajustes) Para(ClaimsPrincipal usuario) =>
        usuario.IsInRole("ADMINISTRADOR") ? ([Hoje, Salao, Entregas, Caixa, Clientes, Cozinha, Estoque, Financeiro, Relatorios], AjustesAdministrador)
        : usuario.IsInRole("GERENTE") ? ([Hoje, Salao, Entregas, Caixa, Clientes, Cozinha, Estoque, Financeiro, Relatorios], AjustesGerente)
        : ([Salao, EntregasAtendente, Caixa, Clientes], null);

    /// <summary>Área da página aberta. O endereço mais específico vence: /Financeiro/Contas é Ajustes, não Financeiro.</summary>
    public static Area? Atual(IEnumerable<Area> areas, string caminho) => areas
        .SelectMany(a => a.Abas.Select(b => b.Url).Append(a.Prefixo ?? a.Url).Select(url => (Area: a, Url: url)))
        .Where(x => Dentro(caminho, x.Url)).OrderByDescending(x => x.Url.Length).Select(x => x.Area).FirstOrDefault();

    public static bool Mesma(string caminho, string url) => caminho.TrimEnd('/').Equals(url.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    private static bool Dentro(string caminho, string url) => Mesma(caminho, url) || (url != "/" && caminho.StartsWith(url + "/", StringComparison.OrdinalIgnoreCase));
}
