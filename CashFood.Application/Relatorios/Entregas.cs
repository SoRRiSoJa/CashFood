namespace CashFood.Application.Relatorios;

/// <summary>Indicadores das entregas concluídas em um período. Prazos e tempos contam só o que foi entregue.</summary>
public class IndicadoresEntrega
{
    public int Entregues { get; init; }
    public int NoPrazo { get; init; }
    public int DePrimeira { get; init; }
    public int NaoEntregues { get; init; }
    public int Canceladas { get; init; }
    public int ComCodigo { get; init; }
    public decimal Faturamento { get; init; }
    public decimal Taxas { get; init; }
    public decimal Repasses { get; init; }
    public decimal? MinutosTotal { get; init; }
    public decimal? Nota { get; init; }
    public int Avaliacoes { get; init; }

    public decimal? PctNoPrazo => Pct(NoPrazo, Entregues);
    /// <summary>Saiu uma vez só e chegou.</summary>
    public decimal? PctDePrimeira => Pct(DePrimeira, Entregues + NaoEntregues);
    public decimal? PctComCodigo => Pct(ComCodigo, Entregues);
    public decimal? PctCanceladas => Pct(Canceladas, Entregues + NaoEntregues + Canceladas);
    public decimal? TicketMedio => Entregues > 0 ? Faturamento / Entregues : null;

    private static decimal? Pct(decimal parte, decimal todo) => todo > 0 ? parte * 100 / todo : null;
}

public sealed class ResumoEntregas : IndicadoresEntrega
{
    public decimal? MinutosPreparo { get; init; }
    public decimal? MinutosEspera { get; init; }
    public decimal? MinutosRota { get; init; }
    public decimal Adicionais { get; init; }
    public decimal HorasDeTurno { get; init; }
    public decimal FaturamentoDaCasa { get; init; }

    public decimal Custo => Repasses + Adicionais;
    public decimal? CustoPorEntrega => Entregues > 0 ? Custo / Entregues : null;
    public decimal? PorHora => HorasDeTurno > 0 ? Entregues / HorasDeTurno : null;
    public decimal? Participacao => FaturamentoDaCasa > 0 ? Faturamento * 100 / FaturamentoDaCasa : null;
}

/// <summary>Os mesmos indicadores por entregador, distância ou bairro.</summary>
public sealed class LinhaEntregas : IndicadoresEntrega
{
    public string Nome { get; init; } = "";
    public decimal? DistanciaKm { get; init; }
    public decimal HorasDeTurno { get; init; }
    public decimal? PorHora => HorasDeTurno > 0 ? Entregues / HorasDeTurno : null;
}

public sealed class MotivoEntrega { public string Motivo { get; init; } = ""; public int Quantidade { get; init; } }

public sealed record RelatorioEntregasDto(ResumoEntregas Resumo, IReadOnlyList<LinhaEntregas> Entregadores, IReadOnlyList<LinhaEntregas> Distancias, IReadOnlyList<LinhaEntregas> Bairros,
    IReadOnlyList<MotivoEntrega> Motivos);

/// <summary>Bloco de entregas da tela Hoje: o que acontece agora e o resultado do período.</summary>
public sealed class EntregasPainel : IndicadoresEntrega
{
    public int NaCozinha { get; init; }
    public int Prontas { get; init; }
    public int EmRota { get; init; }
    public int Atrasadas { get; init; }
    public int Voltaram { get; init; }
    public int EntregadoresEmTurno { get; init; }
}

public sealed record RelatorioEntregas(DateOnly De, DateOnly Ate) : IQuery<RelatorioEntregasDto>, IPeriodo;
public sealed class RelatorioEntregasValidator : PeriodoValidator<RelatorioEntregas>;

public interface IIndicadoresEntregaRepository
{
    Task<RelatorioEntregasDto> RelatorioAsync(DateOnly de, DateOnly ate, CancellationToken ct);
    /// <summary>Nulo enquanto a casa não registrar nenhuma entrega.</summary>
    Task<EntregasPainel?> PainelAsync(DateOnly de, DateOnly ate, CancellationToken ct);
}

public sealed class RelatorioEntregasHandler(IIndicadoresEntregaRepository indicadores) : IRequestHandler<RelatorioEntregas, Resultado<RelatorioEntregasDto>>
{
    public async Task<Resultado<RelatorioEntregasDto>> Handle(RelatorioEntregas q, CancellationToken ct) => await indicadores.RelatorioAsync(q.De, q.Ate, ct);
}
