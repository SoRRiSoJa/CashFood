using System.Text.Json;
using CashFood.Application.Entregas;
using CashFood.Domain.Comum;

namespace CashFood.Web.Comum;

/// <summary>O que o script do mapa precisa para desenhar, já com os textos prontos.</summary>
public static class DadosMapa
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Loja(LojaMapa l, IEnumerable<decimal> raios) => JsonSerializer.Serialize(new { loja = Ponto(l), raios }, Json);

    public static string Ao(MapaEntregas m) => JsonSerializer.Serialize(new
    {
        loja = Ponto(m.Loja),
        raios = m.Faixas.Select(f => f.AteKm),
        entregadores = m.Entregadores.Where(e => e.Ponto is not null).Select(e => new
        {
            e.Id, e.Nome, Iniciais = Iniciais(e.Nome), lat = e.Latitude, lon = e.Longitude, e.SemSinal, naLoja = e.Situacao == Domain.Entregas.SituacaoEntregador.DISPONIVEL,
            texto = $"{e.Nome}: {Situacao(e)}"
        }),
        destinos = m.Entregas.Where(e => e.Latitude is not null && e.Status != StatusEntrega.NAO_ENTREGUE).Select(e => new
        {
            id = e.VendaId, lat = e.Latitude, lon = e.Longitude, status = e.Status.ToString().ToLowerInvariant(), atrasado = e.PrometidaPara < m.GeradoEm,
            texto = $"Pedido {e.VendaId}, {e.Destinatario}. {e.Local}. {((Enum)e.Status).Rotulo()}, {e.PrometidaPara.Prazo()}", url = $"/Entregas/Pedido/{e.VendaId}"
        })
    }, Json);

    public static string Rastreio(Rastreio r) => JsonSerializer.Serialize(new
    {
        loja = r.LojaLatitude is null ? null : new { nome = r.Loja, lat = r.LojaLatitude, lon = r.LojaLongitude },
        entregadores = r.EntregadorLatitude is null ? [] : new[] { new { id = 1, nome = r.Entregador, iniciais = Iniciais(r.Entregador ?? ""), lat = r.EntregadorLatitude, lon = r.EntregadorLongitude, r.SemSinal, naLoja = false, texto = $"{r.Entregador} está aqui" } },
        destinos = r.Latitude is null ? [] : new[] { new { id = r.Pedido, lat = r.Latitude, lon = r.Longitude, status = "casa", atrasado = false, texto = "Seu endereço", url = (string?)null } }
    }, Json);

    /// <summary>Situação do entregador em uma frase: onde está em relação à loja e há quanto tempo se sabe disso.</summary>
    public static string Situacao(EntregadorMapa e)
    {
        var onde = e.DistanciaKm is null ? "sem posição ainda" : e.Situacao == Domain.Entregas.SituacaoEntregador.DISPONIVEL && e.DistanciaKm < 0.15m ? "na loja" : $"a {e.DistanciaKm.Km()} da loja";
        var oque = e.Situacao switch
        {
            Domain.Entregas.SituacaoEntregador.EM_ENTREGA => e.EmRota == 1 ? "com 1 pedido, " : $"com {e.EmRota} pedidos, ",
            Domain.Entregas.SituacaoEntregador.VOLTANDO => "voltando, ",
            _ => ""
        };
        return $"{oque}{onde}{(e.SemSinal && e.RegistradaEm is { } r ? $", sem sinal há {r.HaQuanto()}" : "")}";
    }

    private static object? Ponto(LojaMapa l) => l.Ponto is { } p ? new { nome = l.Nome, lat = p.Latitude, lon = p.Longitude } : null;

    private static string Iniciais(string nome)
    {
        var partes = nome.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return partes.Length == 0 ? "?" : string.Concat(partes.Length == 1 ? partes[0][..1] : $"{partes[0][0]}{partes[^1][0]}").ToUpperInvariant();
    }
}
