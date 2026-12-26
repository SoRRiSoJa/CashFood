using System.Text;
using CashFood.Application.Privacidade;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.Web.Pages;

/// <summary>Situação da casa quanto à LGPD e atendimento aos titulares.</summary>
public sealed class DadosPessoaisModel(ICashFoodApi api) : PaginaBase(api)
{
    public PainelPrivacidade Painel { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct) => Painel = await Api.PrivacidadeAsync(ct);

    public async Task<IActionResult> OnPostExportarAsync(long id, CancellationToken ct)
    {
        var dados = await Tentar(Api.ExportarPessoaAsync(id, ct));
        if (!dados.Sucesso) return Concluir(dados, "", "/DadosPessoais");
        Response.Headers.CacheControl = "no-store";
        return File(Encoding.UTF8.GetBytes(dados.Valor.Json), "application/json", $"dados-pessoais-{id}.json");
    }

    public async Task<IActionResult> OnPostEliminarAsync(long id, CancellationToken ct)
    {
        var r = await Tentar(Api.EliminarPessoaAsync(id, ct));
        return Concluir(r, "Dados eliminados. As vendas continuam nos relatórios, sem identificação.", r.Sucesso ? "/Pessoas/clientes" : $"/Pessoas/clientes/Editar/{id}");
    }

    public async Task<IActionResult> OnPostInativosAsync(CancellationToken ct) =>
        Concluir(await Tentar(Api.EliminarInativosAsync(ct)), "Dados dos clientes sem compra há mais de 2 anos eliminados.", "/DadosPessoais");
}

/// <summary>Aviso público, aberto também pelo cliente e pelo entregador.</summary>
public sealed class PrivacidadeModel(ICashFoodApi api) : PaginaBase(api)
{
    public AvisoPrivacidade Aviso { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct) => Aviso = await Api.AvisoPrivacidadeAsync(ct);
}
