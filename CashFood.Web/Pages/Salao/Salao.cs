using System.Text.Json;
using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Comum;
using CashFood.Application.Entregas;
using CashFood.Application.Produtos;
using CashFood.Application.Vendas;
using CashFood.Domain.Comum;
using CashFood.Web.Comum;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.Web.Pages;

public sealed class SalaoModel(ICashFoodApi api) : PaginaBase(api)
{
    public IReadOnlyList<MesaMapa> Mesas { get; private set; } = [];
    public bool CaixaAberto { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Mesas = await Api.MapaMesasAsync(ct);
        CaixaAberto = await Api.CaixaAtualAsync(ct) is not null;
    }

    public async Task<IActionResult> OnPostAbrirAsync(long mesaId, int pessoas, CancellationToken ct)
    {
        var venda = await Tentar(Api.AbrirMesaAsync(mesaId, new AbrirMesa(mesaId, pessoas), ct));
        return venda.Sucesso ? Redirect($"/Salao/Mesa/{venda.Valor}") : Concluir(venda, "", "/Salao");
    }
}

/// <summary>Lançar itens e receber: igual na mesa e na entrega.</summary>
public abstract class ComandaModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }
    public VendaDto Venda { get; protected set; } = null!;
    public IReadOnlyList<ProdutoResumo> Cardapio { get; private set; } = [];
    public IReadOnlyList<MeioPagamentoDto> Meios { get; private set; } = [];

    protected abstract string Aqui { get; }
    /// <summary>Para onde ir quando o pagamento encerra a venda.</summary>
    protected abstract string Depois { get; }
    /// <summary>Quem está pagando: "da mesa 4", "do pedido 120".</summary>
    public abstract string De { get; }

    protected async Task CarregarComandaAsync(CancellationToken ct)
    {
        Cardapio = [.. (await Api.TodosProdutosAsync([TipoProduto.FICHA_TECNICA, TipoProduto.COMBO, TipoProduto.MERCADORIA], ct)).Where(p => p.PrecoVenda > 0)];
        Meios = [.. (await Api.MeiosAsync(ct)).Where(m => m.Ativo)];
    }

    /// <summary>A comanda montada no navegador chega como JSON; a API valida produto, preço e estoque.</summary>
    public async Task<IActionResult> OnPostLancarAsync(string comanda, Guid chave, CancellationToken ct)
    {
        List<ItemConsumo>? itens;
        try { itens = JsonSerializer.Deserialize<List<ItemConsumo>>(comanda ?? "[]", ConfiguracaoApi.Json); }
        catch (JsonException) { return BadRequest(); }
        return Concluir(await Tentar(Api.RegistrarConsumoAsync(Id, new RegistrarConsumo(Id, itens ?? [], chave), ct)), "Itens lançados.", Aqui);
    }

    public async Task<IActionResult> OnPostQuantidadeAsync(long itemId, decimal quantidade, CancellationToken ct) => quantidade <= 0
        ? await OnPostCancelarAsync(itemId, ct)
        : Concluir(await Tentar(Api.AlterarQuantidadeAsync(Id, itemId, quantidade, ct)), "Quantidade alterada.", Aqui);

    public async Task<IActionResult> OnPostCancelarAsync(long itemId, CancellationToken ct) =>
        Concluir(await Tentar(Api.CancelarItemAsync(Id, itemId, ct)), "Item cancelado e devolvido ao estoque.", Aqui);

    public async Task<IActionResult> OnPostPagarAsync(string modo, long meioId, decimal? valor, int parcelas, decimal? entregue, Dictionary<long, decimal> pagar, Guid chave, CancellationToken ct)
    {
        var itens = modo == "itens" ? pagar.Where(p => p.Value > 0).Select(p => new ItemPago(p.Key, p.Value)).ToList() : null;
        if (itens is { Count: 0 }) { TempData["Erro"] = "Marque ao menos um item para o pagamento parcial."; return LocalRedirect(Aqui); }
        if (modo == "valor" && valor is null or <= 0 && modo == "valor") { TempData["Erro"] = "Informe o valor do pagamento."; return LocalRedirect(Aqui); }
        var comando = new RegistrarPagamento(Id, meioId, modo == "valor" ? valor : null, itens, Math.Max(parcelas, 1), entregue > 0 ? entregue : null, true, chave);
        var pago = await Tentar(Api.PagarAsync(Id, comando, ct));
        if (!pago.Sucesso) return Concluir(pago, "", Aqui);
        var p = pago.Valor;
        var troco = p.Troco > 0 ? $" Troco: {p.Troco.Moeda()}." : "";
        var resto = p.MesaFechada ? "Conta fechada." : p.Saldo > 0 ? $"Falta {p.Saldo.Moeda()}." : "Tudo pago.";
        return Concluir(pago, $"Recebido {p.ValorPago.Moeda()}. {resto}{troco}", p.MesaFechada ? Depois : Aqui);
    }
}

public sealed class MesaModel(ICashFoodApi api) : ComandaModel(api)
{
    public IReadOnlyList<MesaMapa> Mesas { get; private set; } = [];
    public IReadOnlyList<PessoaResumo> Clientes { get; private set; } = [];
    public string? BuscaCliente { get; private set; }

    protected override string Aqui => $"/Salao/Mesa/{Id}";
    protected override string Depois => "/Salao";
    public override string De => $"da mesa {Venda.Venda.Mesa}";

    public async Task<IActionResult> OnGetAsync(string? cliente, CancellationToken ct)
    {
        Venda = await Api.VendaAsync(Id, ct);
        if (Venda.Venda.Canal == CanalVenda.ENTREGA) return Redirect($"/Entregas/Pedido/{Id}");
        if (Venda.Venda.Status != StatusVenda.ABERTA) return Redirect($"/Salao/Conta/{Id}");
        await CarregarComandaAsync(ct);
        Mesas = await Api.MapaMesasAsync(ct);
        BuscaCliente = cliente;
        if (!string.IsNullOrWhiteSpace(cliente))
            Clientes = (await Api.PessoasAsync("clientes", cliente, false, 1, 10, ct)).Itens;
        return Page();
    }

    public async Task<IActionResult> OnPostTransferirItemAsync(long itemId, long destino, decimal quantidade, CancellationToken ct) =>
        Concluir(await Tentar(Api.TransferirItemAsync(Id, itemId, new TransferirItem(Id, itemId, destino, quantidade), ct)), "Item transferido.", Aqui);

    public async Task<IActionResult> OnPostTransferirMesaAsync(long destino, CancellationToken ct) =>
        Concluir(await Tentar(Api.TransferirMesaAsync(Id, new TransferirMesa(Id, destino), ct)), "Mesa transferida.", Aqui);

    public async Task<IActionResult> OnPostClienteAsync(long? clienteId, CancellationToken ct) =>
        Concluir(await Tentar(Api.IdentificarClienteAsync(Id, new IdentificarCliente(Id, clienteId), ct)), clienteId is null ? "Cliente removido." : "Cliente identificado.", Aqui);

    public async Task<IActionResult> OnPostContaAsync(bool solicitada, CancellationToken ct)
    {
        var resultado = await Tentar(Api.SolicitarContaAsync(Id, solicitada, ct));
        return Concluir(resultado, solicitada ? "Conta pedida." : "Pedido de conta desfeito.", resultado.Sucesso && solicitada ? $"/Salao/Conta/{Id}" : Aqui);
    }

    public async Task<IActionResult> OnPostFecharAsync(CancellationToken ct)
    {
        var resultado = await Tentar(Api.FecharMesaAsync(Id, ct));
        return Concluir(resultado, "Mesa liberada.", resultado.Sucesso ? "/Salao" : Aqui);
    }
}

public sealed class ContaModel(ICashFoodApi api) : PaginaBase(api)
{
    public VendaDto Venda { get; private set; } = null!;
    public ParametrosDto Casa { get; private set; } = null!;
    public EntregaResumo? Entrega { get; private set; }

    public async Task OnGetAsync(long id, CancellationToken ct)
    {
        Venda = await Api.VendaAsync(id, ct);
        if (Venda.Venda.Canal == CanalVenda.ENTREGA) Entrega = (await Api.EntregaAsync(id, ct)).Resumo;
        Casa = await Api.ParametrosAsync(ct);
    }
}

public sealed class CaixaModel(ICashFoodApi api) : PaginaBase(api)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }
    public CaixaDto? Caixa { get; private set; }
    public Pagina<CaixaResumo>? Historico { get; private set; }

    public async Task OnGetAsync(int pagina, CancellationToken ct)
    {
        Caixa = Id is null ? await Api.CaixaAtualAsync(ct) : await Api.CaixaAsync(Id.Value, ct);
        if (Id is null && Gerencia) Historico = await Api.CaixasAsync(Math.Max(pagina, 1), ct);
    }

    public async Task<IActionResult> OnPostAbrirAsync(decimal valor, CancellationToken ct) =>
        Concluir(await Tentar(Api.AbrirCaixaAsync(new AbrirCaixa(valor), ct)), "Caixa aberto.", "/Caixa");

    public async Task<IActionResult> OnPostMovimentarAsync(TipoMovimentoCaixa tipo, decimal valor, string descricao, Guid chave, CancellationToken ct) =>
        Concluir(await Tentar(Api.MovimentarCaixaAsync(new MovimentarCaixa(tipo, valor, descricao ?? "", chave), ct)), $"{tipo.Rotulo()} registrada no caixa.".Replace("Suprimento registrada", "Suprimento registrado"), "/Caixa");

    public async Task<IActionResult> OnPostFecharAsync(decimal contado, CancellationToken ct)
    {
        var r = await Tentar(Api.FecharCaixaAsync(new FecharCaixa(contado), ct));
        var diferenca = r.Sucesso ? r.Valor.Caixa.Diferenca ?? 0 : 0;
        return Concluir(r, diferenca == 0 ? "Caixa fechado sem diferença." : $"Caixa fechado com {(diferenca > 0 ? "sobra" : "falta")} de {Math.Abs(diferenca).Moeda()}.", "/Caixa");
    }

    public async Task<IActionResult> OnPostConferirAsync(long id, CancellationToken ct) =>
        Concluir(await Tentar(Api.ConferirCaixaAsync(id, ct)), "Caixa conferido.", $"/Caixa/{id}");
}
