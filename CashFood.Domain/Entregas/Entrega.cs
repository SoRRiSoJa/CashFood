using CashFood.Domain.Comum;

namespace CashFood.Domain.Entregas;

public readonly record struct Ponto(decimal Latitude, decimal Longitude)
{
    private const double RaioDaTerraKm = 6371.0088;

    public static Ponto? De(decimal? latitude, decimal? longitude) => latitude is { } a && longitude is { } o ? new Ponto(a, o) : null;

    public bool Valido => Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180;

    /// <summary>Linha reta (haversine). O caminho pelas ruas costuma ser de 20% a 40% maior.</summary>
    public decimal DistanciaKm(Ponto outro)
    {
        var (lat1, lat2) = (Radianos(Latitude), Radianos(outro.Latitude));
        var (dLat, dLon) = (lat2 - lat1, Radianos(outro.Longitude - Longitude));
        var h = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(lat1) * Math.Cos(lat2) * Math.Pow(Math.Sin(dLon / 2), 2);
        return Math.Round((decimal)(2 * RaioDaTerraKm * Math.Asin(Math.Min(1, Math.Sqrt(h)))), 2);
    }

    private static double Radianos(decimal graus) => (double)graus * Math.PI / 180;
}

/// <summary>Taxa cobrada e prazo prometido até uma distância da loja.</summary>
public sealed record FaixaEntrega(decimal AteKm, decimal Taxa, int Minutos)
{
    /// <summary>A menor faixa que alcança a distância; nula fora da área.</summary>
    public static FaixaEntrega? Para(IEnumerable<FaixaEntrega> faixas, decimal km) => faixas.Where(f => f.AteKm >= km).MinBy(f => f.AteKm);
}

/// <summary>PREPARO → PRONTA → EM_ROTA → ENTREGUE. Quando ninguém recebe, NAO_ENTREGUE volta para PRONTA ou é cancelada.</summary>
public sealed class Entrega
{
    public long VendaId { get; init; }
    public StatusEntrega Status { get; private set; }
    public string Codigo { get; init; } = "";
    public DateTime PrometidaPara { get; init; }
    public DateTime? ProntaEm { get; private set; }
    public DateTime? SaiuEm { get; private set; }
    public DateTime? ConcluidaEm { get; private set; }
    public long? EntregadorId { get; private set; }
    public decimal Repasse { get; private set; }
    public int Tentativas { get; private set; }
    public bool ComCodigo { get; private set; }
    public string? Motivo { get; private set; }

    public Resultado<Nada> MarcarPronta(bool pronta, DateTime agora)
    {
        if (Status is not (StatusEntrega.PREPARO or StatusEntrega.PRONTA)) return Invalida("Só um pedido em preparo pode ser marcado como pronto.");
        (Status, ProntaEm) = pronta ? (StatusEntrega.PRONTA, ProntaEm ?? agora) : (StatusEntrega.PREPARO, (DateTime?)null);
        return Nada.Valor;
    }

    public Resultado<Nada> Despachar(long entregadorId, decimal repasse, DateTime agora)
    {
        if (Status is not (StatusEntrega.PREPARO or StatusEntrega.PRONTA)) return Invalida("O pedido não está aguardando saída.");
        (Status, EntregadorId, Repasse, ProntaEm, SaiuEm, Tentativas) = (StatusEntrega.EM_ROTA, entregadorId, repasse, ProntaEm ?? agora, agora, Tentativas + 1);
        return Nada.Valor;
    }

    /// <summary>Saída lançada por engano: não conta como tentativa.</summary>
    public Resultado<Nada> DesfazerSaida()
    {
        if (Status != StatusEntrega.EM_ROTA) return Invalida("O pedido não está em rota.");
        (Status, EntregadorId, Repasse, SaiuEm, Tentativas) = (StatusEntrega.PRONTA, null, 0, null, Tentativas - 1);
        return Nada.Valor;
    }

    /// <summary>Código errado recusa; sem código, a entrega vale, mas fica marcada como não confirmada pelo cliente.</summary>
    public Resultado<Nada> Entregar(string? codigo, DateTime agora)
    {
        if (Status != StatusEntrega.EM_ROTA) return Invalida("O pedido não está em rota.");
        codigo = Documento.SoDigitos(codigo);
        if (codigo is not null && codigo != Codigo) return Erro.Regra("codigo_incorreto", "O código não confere. Peça ao cliente o código de 4 dígitos do pedido.");
        (Status, ConcluidaEm, ComCodigo, Motivo) = (StatusEntrega.ENTREGUE, agora, codigo is not null, null);
        return Nada.Valor;
    }

    public Resultado<Nada> Falhar(string motivo, DateTime agora)
    {
        if (Status != StatusEntrega.EM_ROTA) return Invalida("O pedido não está em rota.");
        (Status, ConcluidaEm, Motivo) = (StatusEntrega.NAO_ENTREGUE, agora, motivo);
        return Nada.Valor;
    }

    public Resultado<Nada> Reenviar()
    {
        if (Status != StatusEntrega.NAO_ENTREGUE) return Invalida("Só um pedido não entregue pode voltar para a fila.");
        (Status, EntregadorId, Repasse, SaiuEm, ConcluidaEm) = (StatusEntrega.PRONTA, null, 0, null, null);
        return Nada.Valor;
    }

    public Resultado<Nada> Cancelar(string motivo, DateTime agora)
    {
        if (Status is not (StatusEntrega.PREPARO or StatusEntrega.PRONTA or StatusEntrega.NAO_ENTREGUE)) return Invalida("Este pedido não pode mais ser cancelado.");
        (Status, ConcluidaEm, Motivo) = (StatusEntrega.CANCELADA, agora, motivo);
        return Nada.Valor;
    }

    private static Erro Invalida(string mensagem) => Erro.Regra("situacao_invalida", mensagem);
}

public enum SituacaoEntregador { DISPONIVEL, EM_ENTREGA, VOLTANDO }

/// <summary>Regras do rastreamento.</summary>
public static class Rastreamento
{
    /// <summary>Sem leitura nova por este tempo, o mapa avisa que a posição pode estar errada.</summary>
    public static readonly TimeSpan SemSinalApos = TimeSpan.FromMinutes(2);
    /// <summary>Leitura mais imprecisa que isto vem da antena de celular e apontaria outro bairro.</summary>
    public const int PrecisaoMaximaMetros = 500;
    private const decimal RaioDaLojaKm = 0.15m;

    /// <summary>Só vale o que foi lido durante o turno. A tolerância cobre o relógio adiantado do celular.</summary>
    public static bool Aceitar(Ponto ponto, int precisaoMetros, DateTime registradaEm, DateTime inicioTurno, DateTime agora) =>
        ponto.Valido && precisaoMetros <= PrecisaoMaximaMetros && registradaEm >= inicioTurno && registradaEm <= agora.AddMinutes(1);

    public static bool SemSinal(DateTime? registradaEm, DateTime agora) => registradaEm is not { } r || agora - r > SemSinalApos;

    public static SituacaoEntregador Situacao(int emRota, decimal? distanciaDaLojaKm) =>
        emRota > 0 ? SituacaoEntregador.EM_ENTREGA : distanciaDaLojaKm > RaioDaLojaKm ? SituacaoEntregador.VOLTANDO : SituacaoEntregador.DISPONIVEL;
}
