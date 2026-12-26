using CashFood.Application.Cadastros;
using CashFood.Application.Comum;
using CashFood.Application.Relatorios;
using CashFood.Application.Notas;
using CashFood.Application.Seguranca;
using CashFood.Domain.Comum;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CashFood.Web.Pages;

/// <summary>Clientes, fornecedores e funcionários dividem as mesmas telas: na base são papéis de uma pessoa.</summary>
public abstract class PessoasBase(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public string Papel { get; set; } = "";
    public string Titulo => Papel switch { "clientes" => "Clientes", "fornecedores" => "Fornecedores", _ => "Funcionários" };
    public string Singular => Papel switch { "clientes" => "cliente", "fornecedores" => "fornecedor", _ => "funcionário" };
    public bool Funcionario => Papel == "funcionarios";

    public override void OnPageHandlerExecuting(PageHandlerExecutingContext contexto)
    {
        // O atendente só cuida de clientes; a API também recusa.
        if (Papel != "clientes" && !Gerencia) contexto.Result = Forbid();
    }
}

public sealed class PessoasModel(ICashFoodApi api) : PessoasBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public bool Inativos { get; set; }
    public Pagina<PessoaResumo> Lista { get; private set; } = null!;

    public async Task OnGetAsync(int pagina, CancellationToken ct) =>
        Lista = await Api.PessoasAsync(Papel, Busca, Inativos, Math.Max(pagina, 1), 50, ct);

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Tentar(Api.AlterarAtivoAsync(Enum.Parse<Cadastro>(Singular.ToUpperInvariant().Replace('Á', 'A')), id, ativo, ct)), ativo ? "Cadastro reativado." : "Cadastro inativado.", $"/Pessoas/{Papel}");
}

public sealed class PessoaEditarModel(ICashFoodApi api) : PessoasBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    [BindProperty] public PessoaDados Dados { get; set; } = new();
    [BindProperty] public string? Observacao { get; set; }
    [BindProperty] public DadosTrabalhistas? Contrato { get; set; }
    public List<SelectListItem> Estados { get; private set; } = [];
    public List<SelectListItem> Cidades { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (Id is not null && Funcionario) { var f = await Api.FuncionarioAsync(Id.Value, ct); (Dados, Contrato) = (f.Pessoa, f.Contrato); }
        else if (Id is not null) { var p = await Api.ParceiroAsync(Papel, Id.Value, ct); (Dados, Observacao) = (p.Pessoa, p.Observacao); }
        else if (Funcionario) Contrato = new DadosTrabalhistas { DataAdmissao = Formatos.Hoje };
        await CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var salvar = Funcionario ? Api.SalvarAsync(new SalvarFuncionario(Id, Dados, Contrato!), ct)
                : Api.SalvarAsync(Papel, new SalvarParceiro(Papel == "clientes" ? Application.Cadastros.Papel.CLIENTE : Application.Cadastros.Papel.FORNECEDOR, Id, Dados, Observacao), ct);
            if (Aceitar(await Tentar(salvar))) { Avisar($"{Dados.Nome}: cadastro salvo."); return Redirect($"/Pessoas/{Papel}"); }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Estados = Opcoes(await Api.EstadosAsync(ct), e => e.Uf, e => e.Nome);
        if (Dados.Uf is { Length: 2 } uf) Cidades = Opcoes(await Api.CidadesAsync(uf, ct), c => c.Id, c => c.Nome);
    }
}

public sealed class GruposModel(ICashFoodApi api) : PaginaBase(api)
{
    public IReadOnlyList<GrupoDto> Grupos { get; private set; } = [];
    public IReadOnlyList<ItemLista> Categorias { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Grupos = await Api.GruposAsync(ct);
        Categorias = await Api.CategoriasAsync(ct);
    }

    public async Task<IActionResult> OnPostCategoriaAsync(long? id, string? descricao, CancellationToken ct) =>
        Concluir(await Tentar(Api.SalvarAsync(new SalvarCategoria(id, descricao ?? ""), ct)), "Categoria salva.", "/Cadastros/Grupos");
    public async Task<IActionResult> OnPostGrupoAsync(long? id, string? descricao, long categoriaId, CancellationToken ct) =>
        Concluir(await Tentar(Api.SalvarAsync(new SalvarGrupo(id, descricao ?? "", categoriaId), ct)), "Grupo salvo.", "/Cadastros/Grupos");
    public async Task<IActionResult> OnPostExcluirCategoriaAsync(long id, CancellationToken ct) => Concluir(await Tentar(Api.ExcluirCategoriaAsync(id, ct)), "Categoria excluída.", "/Cadastros/Grupos");
    public async Task<IActionResult> OnPostExcluirGrupoAsync(long id, CancellationToken ct) => Concluir(await Tentar(Api.ExcluirGrupoAsync(id, ct)), "Grupo excluído.", "/Cadastros/Grupos");
}

public sealed class MesasModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty] public SalvarMesa Dados { get; set; } = null!;
    public IReadOnlyList<MesaDto> Lista { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        Lista = await Api.MesasAsync(ct);
        Dados = Lista.FirstOrDefault(m => m.Id == id) is { } m ? new(m.Id, m.Numero, m.Capacidade) : new(null, Lista.Select(x => x.Numero).DefaultIfEmpty().Max() + 1, 4);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarAsync(Dados, ct)))) { Avisar($"Mesa {Dados.Numero} salva."); return Redirect("/Cadastros/Mesas"); }
        Lista = await Api.MesasAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Tentar(Api.AlterarAtivoAsync(Cadastro.MESA, id, ativo, ct)), ativo ? "Mesa reativada." : "Mesa inativada.", "/Cadastros/Mesas");
}

public sealed class UsuariosModel(ICashFoodApi api) : PaginaBase(api)
{
    public sealed class Formulario
    {
        public long? Id { get; set; }
        public string Login { get; set; } = "";
        public string? Senha { get; set; }
        public NivelAcesso Nivel { get; set; } = NivelAcesso.ATENDENTE;
        public long? FuncionarioId { get; set; }
        public bool Ativo { get; set; } = true;
    }

    [BindProperty] public Formulario Dados { get; set; } = new();
    public IReadOnlyList<UsuarioDto> Lista { get; private set; } = [];
    public List<SelectListItem> Funcionarios { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        await CarregarAsync(ct);
        if (Lista.FirstOrDefault(u => u.Id == id) is { } u) Dados = new() { Id = u.Id, Login = u.Login, Nivel = u.Nivel, FuncionarioId = u.FuncionarioId, Ativo = u.Ativo };
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var d = Dados;
        if (ModelState.IsValid && Aceitar(await Tentar(Api.SalvarAsync(new SalvarUsuario(d.Id, d.Login ?? "", string.IsNullOrEmpty(d.Senha) ? null : d.Senha, d.Nivel, d.FuncionarioId, d.Ativo), ct))))
        {
            Avisar("Usuário salvo.");
            return Redirect("/Administracao/Usuarios");
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Lista = await Api.UsuariosAsync(ct);
        Funcionarios = Opcoes((await Api.PessoasAsync("funcionarios", null, false, 1, 200, ct)).Itens, f => f.Id, f => f.Nome);
    }
}

public sealed class ParametrosModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty] public ParametrosDto Dados { get; set; } = new();
    public byte[]? LogoAtual { get; private set; }
    public List<SelectListItem> Estados { get; private set; } = [];
    public List<SelectListItem> Cidades { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Dados = await Api.ParametrosAsync(ct);
        LogoAtual = Dados.Logo;
        await CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(IFormFile? logo, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            Dados.Logo = null; // nulo mantém a logo atual
            if (logo is { Length: > 0 and <= 2_000_000 })
            {
                using var memoria = new MemoryStream();
                await logo.CopyToAsync(memoria, ct);
                Dados.Logo = memoria.ToArray();
            }
            if (logo?.Length > 2_000_000) ModelState.AddModelError("", "A logo deve ter até 1 MB.");
            else if (Aceitar(await Tentar(Api.SalvarParametrosAsync(Dados, ct)))) { Avisar("Dados do estabelecimento salvos."); return Redirect("/Administracao/Parametros"); }
        }
        LogoAtual = (await Api.ParametrosAsync(ct)).Logo;
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Estados = Opcoes(await Api.EstadosAsync(ct), e => e.Uf, e => e.Nome);
        if (Dados.Uf is { Length: 2 } uf) Cidades = Opcoes(await Api.CidadesAsync(uf, ct), c => c.Id, c => c.Nome);
    }
}

/// <summary>RF_B11. O arquivo e a senha seguem direto para a API; o Web não guarda nada.</summary>
public sealed class CertificadoModel(ICashFoodApi api) : PaginaBase(api)
{
    public SituacaoSefaz Situacao { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct) => Situacao = await Api.SefazAsync(ct);

    public async Task<IActionResult> OnPostAsync(IFormFile? arquivo, string? senha, CancellationToken ct)
    {
        if (arquivo is not { Length: > 0 and <= EnviarCertificadoValidator.TamanhoMaximo }) { TempData["Erro"] = "Escolha o arquivo do certificado A1, em PFX ou P12."; return Redirect("/Administracao/Certificado"); }
        return Concluir(await Tentar(Api.EnviarCertificadoAsync(Arquivo(arquivo), senha ?? "", ct)),
            "Certificado salvo. A primeira consulta à SEFAZ sai em instantes.", "/Administracao/Certificado");
    }

    public async Task<IActionResult> OnPostRemoverAsync(CancellationToken ct) =>
        Concluir(await Tentar(Api.RemoverCertificadoAsync(ct)), "Certificado removido. As consultas à SEFAZ pararam.", "/Administracao/Certificado");
}

/// <summary>Relatórios por período. Sem datas, abre nos últimos 30 dias.</summary>
public abstract class RelatorioBase(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    public string? Falha { get; private set; }

    protected void Periodo(int diasAntes = 29, int diasDepois = 0) { De ??= Formatos.Hoje.AddDays(-diasAntes); Ate ??= Formatos.Hoje.AddDays(diasDepois); }

    /// <summary>Período inválido mostra o motivo sem derrubar a página.</summary>
    protected async Task<T?> ConsultarAsync<T>(Task<T> consulta) where T : class
    {
        try { return await consulta; }
        catch (ApiException e) when (e.Erro.Tipo == TipoErro.Validacao) { Falha = e.Erro.Campos?.Values.SelectMany(v => v).FirstOrDefault() ?? e.Message; return null; }
    }
}

public sealed class FaturamentoModel(ICashFoodApi api) : RelatorioBase(api)
{
    public IReadOnlyList<FaturamentoDia> Dias { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(); Dias = await ConsultarAsync(Api.FaturamentoAsync(De, Ate, ct)) ?? []; }
}

public sealed class RelatorioEntregasModel(ICashFoodApi api) : RelatorioBase(api)
{
    public RelatorioEntregasDto? Dados { get; private set; }
    public async Task OnGetAsync(CancellationToken ct) { Periodo(); Dados = await ConsultarAsync(Api.RelatorioEntregasAsync(De, Ate, ct)); }
}

public sealed class RankingModel(ICashFoodApi api) : RelatorioBase(api)
{
    [BindProperty(SupportsGet = true)] public OrdemRanking Ordem { get; set; }
    public IReadOnlyList<RankingProduto> Produtos { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(); Produtos = await ConsultarAsync(Api.RankingAsync(De, Ate, Ordem, ct)) ?? []; }
}

public sealed class FluxoModel(ICashFoodApi api) : RelatorioBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Conta { get; set; }
    public FluxoCaixa? Fluxo { get; private set; }
    public List<SelectListItem> Contas { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Periodo(14, 15);
        Contas = Opcoes(await Api.ContasAsync(ct), c => c.Id, c => c.Descricao);
        Fluxo = await ConsultarAsync(Api.FluxoCaixaAsync(De, Ate, Conta, ct));
    }
}

public sealed class MapaClientesModel(ICashFoodApi api) : RelatorioBase(api)
{
    public IReadOnlyList<RegiaoClientes> Regioes { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(89); Regioes = await ConsultarAsync(Api.MapaClientesAsync(De, Ate, ct)) ?? []; }
}
