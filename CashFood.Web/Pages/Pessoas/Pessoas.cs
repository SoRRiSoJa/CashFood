using System.Text.Json;
using System.Text.Json.Nodes;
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
public abstract class PessoasBase(ApiCliente api) : PaginaBase(api)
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

public sealed class PessoasModel(ApiCliente api) : PessoasBase(api)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public bool Inativos { get; set; }
    public Pagina<PessoaResumo> Lista { get; private set; } = null!;

    public async Task OnGetAsync(int pagina, CancellationToken ct) =>
        Lista = await Api.ObterAsync<Pagina<PessoaResumo>>(Consulta.Montar(Papel, ("busca", Busca), ("inativos", Inativos), ("pagina", Math.Max(pagina, 1))), ct);

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Api.AlterarAsync<Nada>($"cadastros/{Singular.ToUpperInvariant().Replace('Á', 'A')}/{id}/ativo", ativo, ct), ativo ? "Cadastro reativado." : "Cadastro inativado.", $"/Pessoas/{Papel}");
}

public sealed class PessoaEditarModel(ApiCliente api) : PessoasBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    [BindProperty] public PessoaDados Dados { get; set; } = new();
    [BindProperty] public string? Observacao { get; set; }
    [BindProperty] public DadosTrabalhistas? Contrato { get; set; }
    public List<SelectListItem> Estados { get; private set; } = [];
    public List<SelectListItem> Cidades { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (Id is not null && Funcionario) { var f = await Api.ObterAsync<FuncionarioDto>($"{Papel}/{Id}", ct); (Dados, Contrato) = (f.Pessoa, f.Contrato); }
        else if (Id is not null) { var p = await Api.ObterAsync<ParceiroDto>($"{Papel}/{Id}", ct); (Dados, Observacao) = (p.Pessoa, p.Observacao); }
        else if (Funcionario) Contrato = new DadosTrabalhistas { DataAdmissao = Formatos.Hoje };
        await CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            object comando = Funcionario ? new SalvarFuncionario(Id, Dados, Contrato!) : new SalvarParceiro(Papel == "clientes" ? Application.Cadastros.Papel.CLIENTE : Application.Cadastros.Papel.FORNECEDOR, Id, Dados, Observacao);
            if (Aceitar(await Api.SalvarAsync(Papel, Id, comando, ct))) { Avisar($"{Dados.Nome}: cadastro salvo."); return Redirect($"/Pessoas/{Papel}"); }
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Estados = Opcoes(await Api.ObterAsync<IReadOnlyList<EstadoDto>>("estados", ct), e => e.Uf, e => e.Nome);
        if (Dados.Uf is { Length: 2 } uf) Cidades = Opcoes(await Api.ObterAsync<IReadOnlyList<ItemLista>>($"estados/{Uri.EscapeDataString(uf)}/cidades", ct), c => c.Id, c => c.Nome);
    }
}

public sealed class GruposModel(ApiCliente api) : PaginaBase(api)
{
    public IReadOnlyList<GrupoDto> Grupos { get; private set; } = [];
    public IReadOnlyList<ItemLista> Categorias { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Grupos = await Api.ObterAsync<IReadOnlyList<GrupoDto>>("grupos", ct);
        Categorias = await Api.ObterAsync<IReadOnlyList<ItemLista>>("categorias", ct);
    }

    public async Task<IActionResult> OnPostCategoriaAsync(long? id, string? descricao, CancellationToken ct) =>
        Concluir(await Api.SalvarAsync("categorias", id, new SalvarCategoria(id, descricao ?? ""), ct), "Categoria salva.", "/Cadastros/Grupos");
    public async Task<IActionResult> OnPostGrupoAsync(long? id, string? descricao, long categoriaId, CancellationToken ct) =>
        Concluir(await Api.SalvarAsync("grupos", id, new SalvarGrupo(id, descricao ?? "", categoriaId), ct), "Grupo salvo.", "/Cadastros/Grupos");
    public async Task<IActionResult> OnPostExcluirCategoriaAsync(long id, CancellationToken ct) => Concluir(await Api.ExcluirAsync($"categorias/{id}", ct), "Categoria excluída.", "/Cadastros/Grupos");
    public async Task<IActionResult> OnPostExcluirGrupoAsync(long id, CancellationToken ct) => Concluir(await Api.ExcluirAsync($"grupos/{id}", ct), "Grupo excluído.", "/Cadastros/Grupos");
}

public sealed class MesasModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty] public SalvarMesa Dados { get; set; } = null!;
    public IReadOnlyList<MesaDto> Lista { get; private set; } = [];

    public async Task OnGetAsync(long? id, CancellationToken ct)
    {
        Lista = await Api.ObterAsync<IReadOnlyList<MesaDto>>("mesas", ct);
        Dados = Lista.FirstOrDefault(m => m.Id == id) is { } m ? new(m.Id, m.Numero, m.Capacidade) : new(null, Lista.Select(x => x.Numero).DefaultIfEmpty().Max() + 1, 4);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (ModelState.IsValid && Aceitar(await Api.SalvarAsync("mesas", Dados.Id, Dados, ct))) { Avisar($"Mesa {Dados.Numero} salva."); return Redirect("/Cadastros/Mesas"); }
        Lista = await Api.ObterAsync<IReadOnlyList<MesaDto>>("mesas", ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAtivoAsync(long id, bool ativo, CancellationToken ct) =>
        Concluir(await Api.AlterarAsync<Nada>($"cadastros/MESA/{id}/ativo", ativo, ct), ativo ? "Mesa reativada." : "Mesa inativada.", "/Cadastros/Mesas");
}

public sealed class UsuariosModel(ApiCliente api) : PaginaBase(api)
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
        if (ModelState.IsValid && Aceitar(await Api.SalvarAsync("usuarios", d.Id, new SalvarUsuario(d.Id, d.Login ?? "", string.IsNullOrEmpty(d.Senha) ? null : d.Senha, d.Nivel, d.FuncionarioId, d.Ativo), ct)))
        {
            Avisar("Usuário salvo.");
            return Redirect("/Administracao/Usuarios");
        }
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Lista = await Api.ObterAsync<IReadOnlyList<UsuarioDto>>("usuarios", ct);
        Funcionarios = Opcoes((await Api.ObterAsync<Pagina<PessoaResumo>>("funcionarios?tamanho=200", ct)).Itens, f => f.Id, f => f.Nome);
    }
}

public sealed class ParametrosModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty] public ParametrosDto Dados { get; set; } = new();
    public byte[]? LogoAtual { get; private set; }
    public List<SelectListItem> Estados { get; private set; } = [];
    public List<SelectListItem> Cidades { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Dados = await Api.ObterAsync<ParametrosDto>("parametros", ct);
        LogoAtual = Dados.Logo;
        await CarregarAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(IFormFile? logo, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var corpo = JsonSerializer.SerializeToNode(Dados, ApiCliente.Json)!.AsObject();
            corpo.Remove("logo");
            if (logo is { Length: > 0 and <= 2_000_000 })
            {
                using var memoria = new MemoryStream();
                await logo.CopyToAsync(memoria, ct);
                corpo["logo"] = JsonValue.Create(Convert.ToBase64String(memoria.ToArray()));
            }
            if (logo?.Length > 2_000_000) ModelState.AddModelError("", "A logo deve ter até 1 MB.");
            else if (Aceitar(await Api.AlterarAsync<Nada>("parametros", corpo, ct))) { Avisar("Dados do estabelecimento salvos."); return Redirect("/Administracao/Parametros"); }
        }
        LogoAtual = (await Api.ObterAsync<ParametrosDto>("parametros", ct)).Logo;
        await CarregarAsync(ct);
        return Page();
    }

    private async Task CarregarAsync(CancellationToken ct)
    {
        Estados = Opcoes(await Api.ObterAsync<IReadOnlyList<EstadoDto>>("estados", ct), e => e.Uf, e => e.Nome);
        if (Dados.Uf is { Length: 2 } uf) Cidades = Opcoes(await Api.ObterAsync<IReadOnlyList<ItemLista>>($"estados/{Uri.EscapeDataString(uf)}/cidades", ct), c => c.Id, c => c.Nome);
    }
}

/// <summary>RF_B11. O arquivo e a senha seguem direto para a API; o Web não guarda nada.</summary>
public sealed class CertificadoModel(ApiCliente api) : PaginaBase(api)
{
    public SituacaoSefaz Situacao { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct) => Situacao = await Api.ObterAsync<SituacaoSefaz>("sefaz", ct);

    public async Task<IActionResult> OnPostAsync(IFormFile? arquivo, string? senha, CancellationToken ct)
    {
        if (arquivo is not { Length: > 0 and <= EnviarCertificadoValidator.TamanhoMaximo }) { TempData["Erro"] = "Escolha o arquivo do certificado A1, em PFX ou P12."; return Redirect("/Administracao/Certificado"); }
        return Concluir(await Api.EnviarArquivoAsync<DadosCertificado>(HttpMethod.Put, "sefaz/certificado", arquivo, ("senha", senha ?? ""), ct),
            "Certificado salvo. A primeira consulta à SEFAZ sai em instantes.", "/Administracao/Certificado");
    }

    public async Task<IActionResult> OnPostRemoverAsync(CancellationToken ct) =>
        Concluir(await Api.ExcluirAsync("sefaz/certificado", ct), "Certificado removido. As consultas à SEFAZ pararam.", "/Administracao/Certificado");
}

/// <summary>Relatórios por período. Sem datas, abre nos últimos 30 dias.</summary>
public abstract class RelatorioBase(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public DateOnly? De { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Ate { get; set; }
    public string? Falha { get; private set; }

    protected void Periodo(int diasAntes = 29, int diasDepois = 0) { De ??= Formatos.Hoje.AddDays(-diasAntes); Ate ??= Formatos.Hoje.AddDays(diasDepois); }

    /// <summary>Período inválido mostra o motivo sem derrubar a página.</summary>
    protected async Task<T?> ConsultarAsync<T>(string caminho, CancellationToken ct) where T : class
    {
        try { return await Api.ObterAsync<T>(caminho, ct); }
        catch (ApiException e) when (e.Erro.Tipo == TipoErro.Validacao) { Falha = e.Erro.Campos?.Values.SelectMany(v => v).FirstOrDefault() ?? e.Message; return null; }
    }
}

public sealed class FaturamentoModel(ApiCliente api) : RelatorioBase(api)
{
    public IReadOnlyList<FaturamentoDia> Dias { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(); Dias = await ConsultarAsync<IReadOnlyList<FaturamentoDia>>(Consulta.Montar("relatorios/faturamento", ("de", De), ("ate", Ate)), ct) ?? []; }
}

public sealed class RankingModel(ApiCliente api) : RelatorioBase(api)
{
    [BindProperty(SupportsGet = true)] public OrdemRanking Ordem { get; set; }
    public IReadOnlyList<RankingProduto> Produtos { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(); Produtos = await ConsultarAsync<IReadOnlyList<RankingProduto>>(Consulta.Montar("relatorios/ranking", ("de", De), ("ate", Ate), ("ordem", Ordem)), ct) ?? []; }
}

public sealed class FluxoModel(ApiCliente api) : RelatorioBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Conta { get; set; }
    public FluxoCaixa? Fluxo { get; private set; }
    public List<SelectListItem> Contas { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Periodo(14, 15);
        Contas = Opcoes(await Api.ObterAsync<IReadOnlyList<ContaCorrenteDto>>("contas-correntes", ct), c => c.Id, c => c.Descricao);
        Fluxo = await ConsultarAsync<FluxoCaixa>(Consulta.Montar("relatorios/fluxo-caixa", ("de", De), ("ate", Ate), ("contaCorrenteId", Conta)), ct);
    }
}

public sealed class MapaClientesModel(ApiCliente api) : RelatorioBase(api)
{
    public IReadOnlyList<RegiaoClientes> Regioes { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) { Periodo(89); Regioes = await ConsultarAsync<IReadOnlyList<RegiaoClientes>>(Consulta.Montar("relatorios/mapa-clientes", ("de", De), ("ate", Ate)), ct) ?? []; }
}
