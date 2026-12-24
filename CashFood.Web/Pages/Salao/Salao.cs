using System.Text.Json;
using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Comum;
using CashFood.Application.Produtos;
using CashFood.Application.Vendas;
using CashFood.Domain.Comum;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.Web.Pages;

public sealed class SalaoModel(ApiCliente api) : PaginaBase(api)
{
    public IReadOnlyList<MesaMapa> Mesas { get; private set; } = [];
    public bool CaixaAberto { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Mesas = await Api.ObterAsync<IReadOnlyList<MesaMapa>>("salao/mesas", ct);
        CaixaAberto = await Api.ObterAsync<CaixaDto?>("caixa/atual", ct) is not null;
    }

    public async Task<IActionResult> OnPostAbrirAsync(long mesaId, int pessoas, CancellationToken ct)
    {
        var venda = await Api.CriarAsync<long>($"salao/mesas/{mesaId}/abrir", new AbrirMesa(mesaId, pessoas), ct);
        return venda.Sucesso ? Redirect($"/Salao/Mesa/{venda.Valor}") : Concluir(venda, "", "/Salao");
    }
}

public sealed class MesaModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    public VendaDto Venda { get; private set; } = null!;
    public IReadOnlyList<ProdutoResumo> Cardapio { get; private set; } = [];
    public IReadOnlyList<MeioPagamentoDto> Meios { get; private set; } = [];
    public IReadOnlyList<MesaMapa> Mesas { get; private set; } = [];
    public IReadOnlyList<PessoaResumo> Clientes { get; private set; } = [];
    public string? BuscaCliente { get; private set; }

    private string Aqui => $"/Salao/Mesa/{Id}";
    private string Api_(string resto) => $"salao/vendas/{Id}{resto}";

    public async Task<IActionResult> OnGetAsync(string? cliente, CancellationToken ct)
    {
        Venda = await Api.ObterAsync<VendaDto>(Api_(""), ct);
        if (Venda.Venda.Status != StatusVenda.ABERTA) return Redirect($"/Salao/Conta/{Id}");
        Cardapio = [.. (await Api.TodosProdutosAsync([TipoProduto.FICHA_TECNICA, TipoProduto.COMBO, TipoProduto.MERCADORIA], ct)).Where(p => p.PrecoVenda > 0)];
        Meios = [.. (await Api.ObterAsync<IReadOnlyList<MeioPagamentoDto>>("meios-pagamento", ct)).Where(m => m.Ativo)];
        Mesas = await Api.ObterAsync<IReadOnlyList<MesaMapa>>("salao/mesas", ct);
        BuscaCliente = cliente;
        if (!string.IsNullOrWhiteSpace(cliente))
            Clientes = (await Api.ObterAsync<Pagina<PessoaResumo>>($"clientes?tamanho=10&busca={Uri.EscapeDataString(cliente)}", ct)).Itens;
        return Page();
    }

    /// <summary>A comanda montada no navegador chega como JSON; a API valida produto, preço e estoque.</summary>
    public async Task<IActionResult> OnPostLancarAsync(string comanda, Guid chave, CancellationToken ct)
    {
        List<ItemConsumo>? itens;
        try { itens = JsonSerializer.Deserialize<List<ItemConsumo>>(comanda ?? "[]", ApiCliente.Json); }
        catch (JsonException) { return BadRequest(); }
        return Concluir(await Api.CriarAsync<Nada>(Api_("/itens"), new RegistrarConsumo(Id, itens ?? [], chave), ct), "Consumo lançado.", Aqui);
    }

    public async Task<IActionResult> OnPostQuantidadeAsync(long itemId, decimal quantidade, CancellationToken ct) => quantidade <= 0
        ? await OnPostCancelarAsync(itemId, ct)
        : Concluir(await Api.AlterarAsync<Nada>(Api_($"/itens/{itemId}/quantidade"), quantidade, ct), "Quantidade alterada.", Aqui);

    public async Task<IActionResult> OnPostCancelarAsync(long itemId, CancellationToken ct) =>
        Concluir(await Api.ExcluirAsync(Api_($"/itens/{itemId}"), ct), "Item cancelado e devolvido ao estoque.", Aqui);

    public async Task<IActionResult> OnPostTransferirItemAsync(long itemId, long destino, decimal quantidade, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<Nada>(Api_($"/itens/{itemId}/transferir"), new TransferirItem(Id, itemId, destino, quantidade), ct), "Item transferido.", Aqui);

    public async Task<IActionResult> OnPostTransferirMesaAsync(long destino, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<Nada>(Api_("/transferir"), new TransferirMesa(Id, destino), ct), "Mesa transferida.", Aqui);

    public async Task<IActionResult> OnPostClienteAsync(long? clienteId, CancellationToken ct) =>
        Concluir(await Api.AlterarAsync<Nada>(Api_("/cliente"), new IdentificarCliente(Id, clienteId), ct), clienteId is null ? "Cliente removido." : "Cliente identificado.", Aqui);

    public async Task<IActionResult> OnPostContaAsync(bool solicitada, CancellationToken ct)
    {
        var resultado = await Api.AlterarAsync<Nada>(Api_("/conta-solicitada"), solicitada, ct);
        return Concluir(resultado, solicitada ? "Conta pedida." : "Pedido de conta desfeito.", resultado.Sucesso && solicitada ? $"/Salao/Conta/{Id}" : Aqui);
    }

    public async Task<IActionResult> OnPostPagarAsync(string modo, long meioId, decimal? valor, int parcelas, decimal? entregue, Dictionary<long, decimal> pagar, Guid chave, CancellationToken ct)
    {
        var itens = modo == "itens" ? pagar.Where(p => p.Value > 0).Select(p => new ItemPago(p.Key, p.Value)).ToList() : null;
        if (itens is { Count: 0 }) { TempData["Erro"] = "Marque ao menos um item para o pagamento parcial."; return LocalRedirect(Aqui); }
        if (modo == "valor" && valor is null or <= 0 && modo == "valor") { TempData["Erro"] = "Informe o valor do pagamento."; return LocalRedirect(Aqui); }
        var comando = new RegistrarPagamento(Id, meioId, modo == "valor" ? valor : null, itens, Math.Max(parcelas, 1), entregue > 0 ? entregue : null, true, chave);
        var pago = await Api.CriarAsync<PagamentoRealizado>(Api_("/pagamentos"), comando, ct);
        if (!pago.Sucesso) return Concluir(pago, "", Aqui);
        var p = pago.Valor;
        var troco = p.Troco > 0 ? $" Troco: {p.Troco.Moeda()}." : "";
        return Concluir(pago, p.MesaFechada ? $"Recebido {p.ValorPago.Moeda()}. Mesa fechada.{troco}" : $"Recebido {p.ValorPago.Moeda()}. Falta {p.Saldo.Moeda()}.{troco}", p.MesaFechada ? "/Salao" : Aqui);
    }

    public async Task<IActionResult> OnPostFecharAsync(CancellationToken ct)
    {
        var resultado = await Api.CriarAsync<Nada>(Api_("/fechar"), null, ct);
        return Concluir(resultado, "Mesa liberada.", resultado.Sucesso ? "/Salao" : Aqui);
    }
}

public sealed class ContaModel(ApiCliente api) : PaginaBase(api)
{
    public VendaDto Venda { get; private set; } = null!;
    public ParametrosDto Casa { get; private set; } = null!;

    public async Task OnGetAsync(long id, CancellationToken ct)
    {
        Venda = await Api.ObterAsync<VendaDto>($"salao/vendas/{id}", ct);
        Casa = await Api.ObterAsync<ParametrosDto>("parametros", ct);
    }
}

public sealed class CaixaModel(ApiCliente api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    public CaixaDto? Caixa { get; private set; }
    public Pagina<CaixaResumo>? Historico { get; private set; }

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Caixa = Id is null ? await Api.ObterAsync<CaixaDto?>("caixa/atual", ct) : await Api.ObterAsync<CaixaDto>($"caixa/{Id}", ct);
        if (Id is null && Gerencia) Historico = await Api.ObterAsync<Pagina<CaixaResumo>>($"caixa?pagina={Math.Max(pagina, 1)}", ct);
    }

    public async Task<IActionResult> OnPostAbrirAsync(decimal valor, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<long>("caixa/abrir", new AbrirCaixa(valor), ct), "Caixa aberto.", "/Caixa");

    public async Task<IActionResult> OnPostMovimentarAsync(TipoMovimentoCaixa tipo, decimal valor, string descricao, Guid chave, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<Nada>("caixa/movimentos", new MovimentarCaixa(tipo, valor, descricao ?? "", chave), ct), $"{tipo.Rotulo()} registrada no caixa.".Replace("Suprimento registrada", "Suprimento registrado"), "/Caixa");

    public async Task<IActionResult> OnPostFecharAsync(decimal contado, CancellationToken ct)
    {
        var r = await Api.CriarAsync<CaixaDto>("caixa/fechar", new FecharCaixa(contado), ct);
        var diferenca = r.Sucesso ? r.Valor.Caixa.Diferenca ?? 0 : 0;
        return Concluir(r, diferenca == 0 ? "Caixa fechado sem diferença." : $"Caixa fechado com {(diferenca > 0 ? "sobra" : "falta")} de {Math.Abs(diferenca).Moeda()}.", "/Caixa");
    }

    public async Task<IActionResult> OnPostConferirAsync(long id, CancellationToken ct) =>
        Concluir(await Api.CriarAsync<Nada>($"caixa/{id}/conferir", null, ct), "Caixa conferido.", $"/Caixa/{id}");
}
