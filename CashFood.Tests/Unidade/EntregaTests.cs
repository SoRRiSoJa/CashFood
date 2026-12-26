using CashFood.Application.Relatorios;
using CashFood.Domain.Comum;
using CashFood.Domain.Entregas;
using CashFood.Domain.Vendas;

namespace CashFood.Tests.Unidade;

public sealed class EntregaTests
{
    private static readonly DateTime Agora = new(2026, 12, 25, 22, 0, 0, DateTimeKind.Utc);
    private static readonly Ponto Loja = new(-22.120000m, -51.390000m);

    private static Entrega Nova() => new() { VendaId = 1, Codigo = "0427", PrometidaPara = Agora.AddMinutes(45) };
    private static Entrega EmRota()
    {
        var e = Nova();
        Assert.True(e.Despachar(7, 6, Agora).Sucesso);
        return e;
    }

    [Fact]
    public void Distancia_confere_com_valores_conhecidos()
    {
        // Um grau de latitude: 111,2 km. São Paulo a Rio de Janeiro: cerca de 361 km em linha reta.
        Assert.Equal(111.20m, new Ponto(0, 0).DistanciaKm(new Ponto(1, 0)), 1);
        Assert.InRange(new Ponto(-23.5505m, -46.6333m).DistanciaKm(new Ponto(-22.9068m, -43.1729m)), 355, 366);
        Assert.Equal(0, Loja.DistanciaKm(Loja));
        Assert.False(new Ponto(91, 0).Valido);
    }

    [Theory]
    [InlineData(0.5, 5)]
    [InlineData(3, 5)]
    [InlineData(3.01, 9)]
    [InlineData(8, 9)]
    [InlineData(8.5, null)]
    public void Faixa_e_a_menor_que_alcanca(double km, int? taxa) =>
        Assert.Equal(taxa, (int?)FaixaEntrega.Para([new(8, 9, 60), new(3, 5, 40)], (decimal)km)?.Taxa);

    [Fact]
    public void Caminho_completo_guarda_os_horarios()
    {
        var e = Nova();
        Assert.True(e.MarcarPronta(true, Agora).Sucesso);
        Assert.True(e.Despachar(7, 6, Agora.AddMinutes(5)).Sucesso);
        Assert.True(e.Entregar("0427", Agora.AddMinutes(20)).Sucesso);
        Assert.Equal((StatusEntrega.ENTREGUE, Agora, Agora.AddMinutes(5), Agora.AddMinutes(20), true, 1, 6m), (e.Status, e.ProntaEm, e.SaiuEm, e.ConcluidaEm, e.ComCodigo, e.Tentativas, e.Repasse));
        Assert.False(e.Cancelar("tarde demais", Agora).Sucesso);
        Assert.False(e.Entregar(null, Agora).Sucesso);
    }

    [Fact]
    public void Codigo_errado_recusa_e_sem_codigo_fica_marcado()
    {
        var e = EmRota();
        Assert.Equal("codigo_incorreto", e.Entregar("1111", Agora).Erro!.Codigo);
        Assert.Equal(StatusEntrega.EM_ROTA, e.Status);
        Assert.True(e.Entregar("  ", Agora).Sucesso);
        Assert.False(e.ComCodigo);
    }

    [Fact]
    public void Reenvio_conta_tentativa_e_saida_desfeita_nao()
    {
        var e = EmRota();
        Assert.True(e.DesfazerSaida().Sucesso);
        Assert.Equal((StatusEntrega.PRONTA, 0, null), (e.Status, e.Tentativas, e.EntregadorId));
        e.Despachar(7, 6, Agora);
        Assert.True(e.Falhar("Ninguém atendeu", Agora).Sucesso);
        Assert.True(e.Reenviar().Sucesso);
        Assert.Equal((StatusEntrega.PRONTA, 0m, null), (e.Status, e.Repasse, e.ConcluidaEm));
        e.Despachar(8, 7, Agora);
        Assert.Equal((2, 8L), (e.Tentativas, e.EntregadorId!.Value));
    }

    [Fact]
    public void Leitura_do_gps_so_vale_no_turno_e_com_precisao()
    {
        var inicio = Agora.AddHours(-1);
        Assert.True(Rastreamento.Aceitar(Loja, 12, Agora, inicio, Agora));
        Assert.False(Rastreamento.Aceitar(Loja, 12, inicio.AddSeconds(-1), inicio, Agora));
        Assert.False(Rastreamento.Aceitar(Loja, 12, Agora.AddMinutes(5), inicio, Agora));
        Assert.False(Rastreamento.Aceitar(Loja, 1500, Agora, inicio, Agora));
        Assert.True(Rastreamento.SemSinal(null, Agora));
        Assert.True(Rastreamento.SemSinal(Agora.AddMinutes(-3), Agora));
        Assert.False(Rastreamento.SemSinal(Agora.AddSeconds(-30), Agora));
    }

    [Theory]
    [InlineData(1, 0.0, SituacaoEntregador.EM_ENTREGA)]
    [InlineData(0, 0.05, SituacaoEntregador.DISPONIVEL)]
    [InlineData(0, 2.0, SituacaoEntregador.VOLTANDO)]
    [InlineData(0, null, SituacaoEntregador.DISPONIVEL)]
    public void Situacao_sai_dos_pedidos_e_da_distancia(int emRota, double? km, SituacaoEntregador esperada) => Assert.Equal(esperada, Rastreamento.Situacao(emRota, (decimal?)km));

    [Fact]
    public void Venda_de_entrega_soma_a_taxa_e_so_encerra_na_porta()
    {
        Venda V(StatusEntrega s) => new() { Canal = CanalVenda.ENTREGA, TaxaEntrega = 5, StatusEntrega = s, Itens = [new ItemVenda { Id = 1, Quantidade = 2, PrecoUnitario = 10 }] };
        Assert.Equal(25, V(StatusEntrega.PREPARO).Total);
        Assert.Null(V(StatusEntrega.PRONTA).ExigirAlteravel());
        Assert.Equal("pedido_saiu", V(StatusEntrega.EM_ROTA).ExigirAlteravel()!.Codigo);
        Assert.False(V(StatusEntrega.EM_ROTA).PodeEncerrar);
        Assert.True(V(StatusEntrega.ENTREGUE).PodeEncerrar);
        Assert.NotNull(V(StatusEntrega.PREPARO).ExigirSalao());
        // O pagamento por itens não cobra a taxa sozinho; ela fica no saldo.
        Assert.Equal(20, V(StatusEntrega.PREPARO).TotalizarParcial([(1, 2)]).Valor);
    }

    [Fact]
    public void Indicadores_nao_dividem_por_zero_e_painel_separa_o_salao()
    {
        var vazio = new ResumoEntregas();
        Assert.Null(vazio.PctNoPrazo ?? vazio.CustoPorEntrega ?? vazio.PorHora ?? vazio.TicketMedio ?? vazio.Participacao);
        var r = new ResumoEntregas { Entregues = 9, NoPrazo = 8, DePrimeira = 9, NaoEntregues = 1, Repasses = 54, Adicionais = 36, HorasDeTurno = 4.5m };
        Assert.Equal((90m, 10m, 2m), (r.PctDePrimeira, r.CustoPorEntrega, r.PorHora));
        // 3 mesas com 6 pessoas e R$ 300; uma entrega de R$ 60, dos quais R$ 10 de taxa.
        var v = new VendasPainel { Faturamento = 360, Vendas = 4, Pessoas = 6, Custo = 105, Minutos = 150, Entregas = 1, FaturamentoEntregas = 60, TaxasEntrega = 10 };
        Assert.Equal((50m, 100m, 50m, 30m), (v.GastoPorPessoa, v.GastoPorMesa, v.Permanencia, v.Cmv));
    }
}
