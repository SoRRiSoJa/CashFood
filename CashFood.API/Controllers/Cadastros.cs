using CashFood.Application.Cadastros;
using CashFood.API.Comum;
using CashFood.Application.Comum;
using CashFood.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.API.Controllers;

/// <summary>RF_B2.</summary>
public sealed class ClientesController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<Pagina<PessoaResumo>>> Listar(string? busca, CancellationToken ct, bool inativos = false, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarParceiros(Papel.CLIENTE, busca, inativos, Pagina(pagina, tamanho)), ct);
    [HttpGet("{id:long}")] public Task<ActionResult<ParceiroDto>> Obter(long id, CancellationToken ct) => Enviar(new ObterParceiro(Papel.CLIENTE, id), ct);
    [HttpPost] public Task<ActionResult<long>> Criar(SalvarParceiro c, CancellationToken ct) => Enviar(c with { Id = null, Papel = Papel.CLIENTE }, ct);
    [HttpPut("{id:long}")] public Task<ActionResult<long>> Alterar(long id, SalvarParceiro c, CancellationToken ct) => Enviar(c with { Id = id, Papel = Papel.CLIENTE }, ct);
}

/// <summary>RF_B1.</summary>
[Authorize(Roles = Perfis.Gerencia)]
public sealed class FornecedoresController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<Pagina<PessoaResumo>>> Listar(string? busca, CancellationToken ct, bool inativos = false, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarParceiros(Papel.FORNECEDOR, busca, inativos, Pagina(pagina, tamanho)), ct);
    [HttpGet("{id:long}")] public Task<ActionResult<ParceiroDto>> Obter(long id, CancellationToken ct) => Enviar(new ObterParceiro(Papel.FORNECEDOR, id), ct);
    [HttpPost] public Task<ActionResult<long>> Criar(SalvarParceiro c, CancellationToken ct) => Enviar(c with { Id = null, Papel = Papel.FORNECEDOR }, ct);
    [HttpPut("{id:long}")] public Task<ActionResult<long>> Alterar(long id, SalvarParceiro c, CancellationToken ct) => Enviar(c with { Id = id, Papel = Papel.FORNECEDOR }, ct);
}

/// <summary>RF_B3.</summary>
[Authorize(Roles = Perfis.Gerencia)]
public sealed class FuncionariosController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<Pagina<PessoaResumo>>> Listar(string? busca, CancellationToken ct, bool inativos = false, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarFuncionarios(busca, inativos, Pagina(pagina, tamanho)), ct);
    [HttpGet("{id:long}")] public Task<ActionResult<FuncionarioDto>> Obter(long id, CancellationToken ct) => Enviar(new ObterFuncionario(id), ct);
    [HttpPost] public Task<ActionResult<long>> Criar(SalvarFuncionario c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("{id:long}")] public Task<ActionResult<long>> Alterar(long id, SalvarFuncionario c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
}

/// <summary>RF_B4, RF_B5, RF_B7, mesas, parâmetros e listas de apoio.</summary>
[Route("api/v1")]
public sealed class CadastrosController(ISender m) : ApiController(m)
{
    [HttpGet("estados")] public Task<ActionResult<IReadOnlyList<EstadoDto>>> Estados(CancellationToken ct) => Enviar(new ListarEstados(), ct);
    [HttpGet("estados/{uf}/cidades")] public Task<ActionResult<IReadOnlyList<ItemLista>>> Cidades(string uf, CancellationToken ct) => Enviar(new ListarCidades(uf), ct);
    [HttpGet("bancos")] public Task<ActionResult<IReadOnlyList<ItemLista>>> Bancos(CancellationToken ct) => Enviar(new ListarBancos(), ct);

    [HttpGet("categorias")] public Task<ActionResult<IReadOnlyList<ItemLista>>> Categorias(CancellationToken ct) => Enviar(new ListarCategorias(), ct);
    [HttpPost("categorias"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> CriarCategoria(SalvarCategoria c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("categorias/{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> AlterarCategoria(long id, SalvarCategoria c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpDelete("categorias/{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> ExcluirCategoria(long id, CancellationToken ct) => Enviar(new ExcluirCategoria(id), ct);

    [HttpGet("grupos")] public Task<ActionResult<IReadOnlyList<GrupoDto>>> Grupos(CancellationToken ct) => Enviar(new ListarGrupos(), ct);
    [HttpPost("grupos"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> CriarGrupo(SalvarGrupo c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("grupos/{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> AlterarGrupo(long id, SalvarGrupo c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpDelete("grupos/{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<Nada>> ExcluirGrupo(long id, CancellationToken ct) => Enviar(new ExcluirGrupo(id), ct);

    [HttpGet("contas-correntes"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<IReadOnlyList<ContaCorrenteDto>>> Contas(CancellationToken ct) => Enviar(new ListarContas(), ct);
    [HttpPost("contas-correntes"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> CriarConta(SalvarContaCorrente c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("contas-correntes/{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> AlterarConta(long id, SalvarContaCorrente c, CancellationToken ct) => Enviar(c with { Id = id }, ct);

    [HttpGet("meios-pagamento")] public Task<ActionResult<IReadOnlyList<MeioPagamentoDto>>> Meios(CancellationToken ct) => Enviar(new ListarMeios(), ct);
    [HttpPost("meios-pagamento"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> CriarMeio(SalvarMeioPagamento c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("meios-pagamento/{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> AlterarMeio(long id, SalvarMeioPagamento c, CancellationToken ct) => Enviar(c with { Id = id }, ct);

    [HttpGet("mesas")] public Task<ActionResult<IReadOnlyList<MesaDto>>> Mesas(CancellationToken ct) => Enviar(new ListarMesas(), ct);
    [HttpPost("mesas"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> CriarMesa(SalvarMesa c, CancellationToken ct) => Enviar(c with { Id = null }, ct);
    [HttpPut("mesas/{id:long}"), Authorize(Roles = Perfis.Gerencia)] public Task<ActionResult<long>> AlterarMesa(long id, SalvarMesa c, CancellationToken ct) => Enviar(c with { Id = id }, ct);

    [HttpGet("parametros")] public Task<ActionResult<ParametrosDto>> Parametros(CancellationToken ct) => Enviar(new ObterParametros(), ct);
    [HttpPut("parametros"), Authorize(Roles = Perfis.Administracao)] public Task<ActionResult<Nada>> SalvarParametros(ParametrosDto d, CancellationToken ct) => Enviar(new SalvarParametros(d), ct);

    /// <summary>Ativa ou inativa um cadastro (exclusão lógica).</summary>
    [HttpPut("cadastros/{cadastro}/{id:long}/ativo"), Authorize(Roles = Perfis.Gerencia)]
    public Task<ActionResult<Nada>> AlterarAtivo(Cadastro cadastro, long id, [FromBody] bool ativo, CancellationToken ct) => Enviar(new AlterarAtivo(cadastro, id, ativo), ct);
}
