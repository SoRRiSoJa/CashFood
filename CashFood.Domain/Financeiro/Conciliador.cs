using System.Globalization;
using System.Text;
using CashFood.Domain.Comum;

namespace CashFood.Domain.Financeiro;

public sealed record LinhaExtrato(long Id, DateOnly Data, decimal Valor, string Descricao);

/// <summary>Título que pode corresponder a uma linha do extrato. A data prevista é a do pagamento ou, em aberto, a do vencimento.</summary>
public sealed record CandidatoConciliacao(long TituloId, TipoTitulo Tipo, long MeioId, TipoMeioPagamento Meio, DateOnly DataPrevista, decimal Liquido,
    string Favorecido, bool Aberto, DateOnly Emissao);

/// <summary>
/// Sugere quais títulos formam cada linha do extrato. Só sugere quando o valor fecha; quem confirma é a pessoa.
/// Ordem: valor igual no dia, depósitos que somam várias vendas de cartão, valor igual em data próxima.
/// </summary>
public static class Conciliador
{
    private const int DiasPagar = 10, DiasReceber = 5, DiasPorDeposito = 4;

    public static IReadOnlyDictionary<long, IReadOnlyList<long>> Sugerir(IReadOnlyList<LinhaExtrato> linhas, IReadOnlyList<CandidatoConciliacao> candidatos)
    {
        var sugestoes = new Dictionary<long, IReadOnlyList<long>>();
        var livres = candidatos.ToDictionary(c => c.TituloId);
        var porValor = candidatos.ToLookup(c => (c.Tipo, c.Liquido));

        CasarUmParaUm(1);
        CasarDepositos();
        CasarUmParaUm(int.MaxValue);
        return sugestoes;

        void CasarUmParaUm(int distanciaMaxima)
        {
            var pares = (from l in linhas
                         where !sugestoes.ContainsKey(l.Id)
                         from c in porValor[(TipoDe(l.Valor), Math.Abs(l.Valor))]
                         let distancia = Math.Abs(c.DataPrevista.DayNumber - l.Data.DayNumber)
                         where livres.ContainsKey(c.TituloId) && Possivel(l, c) && distancia <= Math.Min(distanciaMaxima, c.Tipo == TipoTitulo.PAGAR ? DiasPagar : DiasReceber)
                         select (Linha: l, Candidato: c, Distancia: distancia, Nome: Cita(l.Descricao, c.Favorecido)))
                .OrderByDescending(p => p.Nome).ThenBy(p => p.Distancia).ThenBy(p => p.Linha.Id).ThenBy(p => p.Candidato.TituloId).ToList();
            var porLinha = pares.ToLookup(p => p.Linha.Id);
            var ambiguas = new HashSet<long>();
            foreach (var p in pares)
            {
                if (sugestoes.ContainsKey(p.Linha.Id) || ambiguas.Contains(p.Linha.Id) || !livres.ContainsKey(p.Candidato.TituloId)) continue;
                // Duas contas de mesmo valor e fornecedores diferentes: trocar uma pela outra seria um erro. Melhor não sugerir.
                if (p.Candidato.Tipo == TipoTitulo.PAGAR && porLinha[p.Linha.Id].Any(o => livres.ContainsKey(o.Candidato.TituloId)
                    && o.Nome == p.Nome && o.Distancia == p.Distancia && o.Candidato.Favorecido != p.Candidato.Favorecido))
                {
                    ambiguas.Add(p.Linha.Id);
                    continue;
                }
                Aceitar(p.Linha.Id, [p.Candidato.TituloId]);
            }
        }

        void CasarDepositos()
        {
            foreach (var linha in linhas.Where(l => l.Valor > 0 && !sugestoes.ContainsKey(l.Id)).OrderBy(l => l.Data).ThenBy(l => l.Id))
                if (Deposito(linha) is { } titulos) Aceitar(linha.Id, titulos);
        }

        // A operadora deposita o total do dia, ou do fim de semana inteiro, por bandeira, por tipo de cartão ou tudo junto.
        IReadOnlyList<long>? Deposito(LinhaExtrato linha)
        {
            var proximos = livres.Values.Where(c => c.Tipo == TipoTitulo.RECEBER && Possivel(linha, c)
                && c.DataPrevista.DayNumber - linha.Data.DayNumber is >= -(DiasReceber + DiasPorDeposito) and <= 1).ToList();
            var cartoes = proximos.Where(c => c.Meio is TipoMeioPagamento.CARTAO_CREDITO or TipoMeioPagamento.CARTAO_DEBITO).ToList();
            var grupos = proximos.GroupBy(c => c.MeioId).Select(g => g.ToList())
                .Concat(cartoes.GroupBy(c => c.Meio).Select(g => g.ToList())).Append(cartoes);
            foreach (var grupo in grupos)
            {
                var dias = grupo.GroupBy(c => c.DataPrevista).OrderByDescending(g => g.Key).ToList();
                for (var fim = 0; fim < dias.Count; fim++)
                {
                    var soma = 0m;
                    var titulos = new List<long>();
                    for (var i = fim; i < dias.Count && dias[fim].Key.DayNumber - dias[i].Key.DayNumber < DiasPorDeposito; i++)
                    {
                        soma += dias[i].Sum(c => c.Liquido);
                        titulos.AddRange(dias[i].Select(c => c.TituloId));
                        // A taxa é arredondada venda a venda aqui, e às vezes no total pela operadora.
                        if (titulos.Count > 1 && Math.Abs(soma - linha.Valor) <= 0.01m * titulos.Count) return titulos;
                    }
                }
            }
            return null;
        }

        void Aceitar(long linha, IReadOnlyList<long> titulos)
        {
            sugestoes[linha] = titulos;
            foreach (var t in titulos) livres.Remove(t);
        }
    }

    public static TipoTitulo TipoDe(decimal valor) => valor > 0 ? TipoTitulo.RECEBER : TipoTitulo.PAGAR;

    private static bool Possivel(LinhaExtrato l, CandidatoConciliacao c) => !c.Aberto || c.Emissao <= l.Data;

    /// <summary>A descrição do banco traz alguma palavra do nome do favorecido.</summary>
    private static bool Cita(string descricao, string favorecido)
    {
        var texto = SemAcento(descricao);
        return SemAcento(favorecido).Split([' ', '.', ',', '-', '/'], StringSplitOptions.RemoveEmptyEntries).Any(p => p.Length >= 4 && texto.Contains(p, StringComparison.Ordinal));
    }

    private static string SemAcento(string texto) => string.Concat(texto.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToUpperInvariant();
}
