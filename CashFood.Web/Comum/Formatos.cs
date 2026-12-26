using System.Globalization;
using CashFood.Application.Relatorios;
using CashFood.Application.Vendas;
using CashFood.Domain.Comum;
using CashFood.Domain.Entregas;

namespace CashFood.Web.Comum;

public static class Formatos
{
    public static readonly CultureInfo Br = new("pt-BR");
    public static TimeZoneInfo Fuso { get; set; } = TimeZoneInfo.Utc;

    public static string Moeda(this decimal v) => v.ToString("C2", Br).Replace(' ', '\u00a0');
    public static string Moeda(this decimal? v) => v?.Moeda() ?? "–";
    /// <summary>Custo por grama ou mililitro precisa de mais casas que um preço.</summary>
    public static string Custo(this decimal v) => v is > 0 and < 0.1m ? $"R$\u00a0{v.ToString("0.0000", Br)}" : v.Moeda();
    public static string Qtd(this decimal v) => v.ToString("#,##0.####", Br);
    public static string Pct(this decimal v) => v.ToString("0.0", Br) + "%";
    public static string Pct(this decimal? v) => v?.Pct() ?? "–";
    public static string Dia(this DateOnly d) => d.ToString("dd/MM/yyyy", Br);
    public static string Dia(this DateOnly? d) => d?.Dia() ?? "–";
    public static DateTime Local(this DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.ToUniversalTime(), DateTimeKind.Utc), Fuso);
    public static string DataHora(this DateTime utc) => utc.Local().ToString("dd/MM/yyyy HH:mm", Br);
    public static string Hora(this DateTime utc) => utc.Local().ToString("HH:mm", Br);
    public static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Fuso));

    public static string Km(this decimal? v) => v is null ? "–" : $"{v.Value.ToString("0.0", Br)} km";
    public static string Minutos(this decimal? v) => v is null ? "–" : v < 60 ? $"{v:0}\u00a0min" : $"{(int)v / 60}h{(int)v % 60:00}";
    /// <summary>Quanto falta para o horário prometido, ou quanto já passou.</summary>
    public static string Prazo(this DateTime prometida) => (int)Math.Round((prometida.ToUniversalTime() - DateTime.UtcNow).TotalMinutes) switch
    {
        0 => "vence agora", > 0 and var m => $"faltam {((decimal?)m).Minutos()}", var m => $"atrasado {((decimal?)-m).Minutos()}"
    };
    public static string Telefone(string? t) => t?.Length switch { 11 => $"({t[..2]}) {t[2..7]}-{t[7..]}", 10 => $"({t[..2]}) {t[2..6]}-{t[6..]}", _ => t ?? "" };

    public static string HaQuanto(this DateTime utc)
    {
        var t = DateTime.UtcNow - utc.ToUniversalTime();
        return t.TotalMinutes < 1 ? "agora" : t.TotalHours < 1 ? $"{(int)t.TotalMinutes} min" : $"{(int)t.TotalHours}h{t.Minutes:00}";
    }

    public static string MascararDocumento(string? d) => d?.Length switch
    {
        11 => $"{d[..3]}.{d[3..6]}.{d[6..9]}-{d[9..]}",
        14 => $"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}",
        _ => d ?? "–"
    };

    public static string Rotulo(this Enum valor) => valor switch
    {
        TipoProduto.INSUMO => "Insumo", TipoProduto.MERCADORIA => "Mercadoria", TipoProduto.PRE_PREPARO => "Pré-preparo",
        TipoProduto.FICHA_TECNICA => "Ficha técnica", TipoProduto.COMBO => "Combo",
        UnidadeMedida.KG => "kg", UnidadeMedida.G => "g", UnidadeMedida.MG => "mg", UnidadeMedida.L => "L", UnidadeMedida.ML => "ml", UnidadeMedida.CM => "cm", UnidadeMedida.UN => "un",
        NivelAcesso.ADMINISTRADOR => "Administrador", NivelAcesso.GERENTE => "Gerente", NivelAcesso.ATENDENTE => "Atendente", NivelAcesso.ENTREGADOR => "Entregador",
        TipoMeioPagamento.DINHEIRO => "Dinheiro", TipoMeioPagamento.PIX => "Pix ou transferência", TipoMeioPagamento.CARTAO_DEBITO => "Cartão de débito",
        TipoMeioPagamento.CARTAO_CREDITO => "Cartão de crédito", TipoMeioPagamento.CHEQUE => "Cheque",
        SituacaoTributaria.NAO_INCIDENTE => "Não incidente", SituacaoTributaria.SERVICO => "Serviço", SituacaoTributaria.SUBSTITUICAO_TRIBUTARIA => "Substituição tributária",
        SituacaoTributaria.ISENTO => "Isento", SituacaoTributaria.TRIBUTADO => "Tributado",
        Sexo.FEMININO => "Feminino", Sexo.MASCULINO => "Masculino",
        StatusTitulo.ABERTO => "Em aberto", StatusTitulo.QUITADO => "Quitado", StatusTitulo.CANCELADO => "Cancelado",
        StatusEntrega.PREPARO => "Na cozinha", StatusEntrega.PRONTA => "Pronto", StatusEntrega.EM_ROTA => "Em rota", StatusEntrega.ENTREGUE => "Entregue",
        StatusEntrega.NAO_ENTREGUE => "Não entregue", StatusEntrega.CANCELADA => "Cancelado",
        Veiculo.MOTO => "Moto", Veiculo.BICICLETA => "Bicicleta", Veiculo.CARRO => "Carro", Veiculo.A_PE => "A pé",
        SituacaoEntregador.DISPONIVEL => "Na loja", SituacaoEntregador.EM_ENTREGA => "Em entrega", SituacaoEntregador.VOLTANDO => "Voltando",
        TipoMovimentoCaixa.SANGRIA => "Sangria", TipoMovimentoCaixa.SUPRIMENTO => "Suprimento",
        TipoMovimentoEstoque.ENTRADA => "Entrada", TipoMovimentoEstoque.SAIDA => "Saída",
        OrigemMovimento.COMPRA => "Compra", OrigemMovimento.PRODUCAO => "Produção", OrigemMovimento.VENDA => "Venda", OrigemMovimento.ESTORNO => "Estorno", OrigemMovimento.AJUSTE => "Ajuste",
        SituacaoNfe.AUTORIZADA => "Autorizada", SituacaoNfe.DENEGADA => "Denegada", SituacaoNfe.CANCELADA => "Cancelada",
        StatusExtrato.PENDENTE => "Pendentes", StatusExtrato.CONCILIADO => "Conciliadas", StatusExtrato.IGNORADO => "Ignoradas",
        PeriodoPainel.HOJE => "Hoje", PeriodoPainel.SETE_DIAS => "7 dias", PeriodoPainel.QUATRO_SEMANAS => "4 semanas",
        StatusMesa.LIVRE => "Livre", StatusMesa.OCUPADA => "Ocupada", StatusMesa.CONTA_PEDIDA => "Conta pedida",
        _ => valor.ToString()
    };
}
