using CashFood.Domain.Comum;
using CashFood.Domain.Vendas;

namespace CashFood.Domain.Financeiro;

public sealed record MeioPagamento(long Id, string Descricao, TipoMeioPagamento Tipo, int PrazoRecebimento, int MaxParcelas, decimal Taxa, long ContaCorrenteId);

public sealed class Titulo
{
    public long Id { get; init; }
    public TipoTitulo Tipo { get; init; }
    public string Favorecido { get; init; } = "";
    public string Descricao { get; init; } = "";
    public string? Observacao { get; set; }
    public DateOnly DataEmissao { get; init; }
    public DateOnly DataVencimento { get; init; }
    public DateOnly? DataPagamento { get; private set; }
    public int Parcela { get; init; } = 1;
    public int TotalParcelas { get; init; } = 1;
    public decimal ValorBruto { get; init; }
    public decimal Encargos { get; init; }
    public decimal Desconto { get; private set; }
    public decimal Acrescimo { get; private set; }
    public decimal TaxaCartao { get; init; }
    public decimal? ValorPago { get; private set; }
    public long MeioPagamentoId { get; init; }
    public long ContaCorrenteId { get; init; }
    public long? CaixaId { get; init; }
    public long? VendaId { get; init; }
    public long? NotaFiscalId { get; init; }
    public StatusTitulo Status { get; private set; }

    public decimal ValorDevido => ValorBruto + Encargos + Acrescimo - Desconto;
    /// <summary>O que passa pela conta bancária: a operadora já deposita sem a taxa do cartão.</summary>
    public decimal ValorLiquido => (ValorPago ?? ValorDevido) - TaxaCartao;

    public static Resultado<Titulo> Lancar(TipoTitulo tipo, string favorecido, string descricao, string? observacao,
        DateOnly emissao, DateOnly vencimento, decimal valor, decimal encargos, decimal desconto, MeioPagamento meio, long? notaFiscalId = null,
        int parcela = 1, int totalParcelas = 1)
    {
        if (valor <= 0) return Erro.Regra("valor_invalido", "O valor do título deve ser maior que zero.");
        if (encargos < 0) return Erro.Regra("valor_invalido", "Encargos não podem ser negativos.");
        if (desconto < 0 || desconto >= valor) return Erro.Regra("desconto_invalido", "O desconto deve ser menor que o valor do título.");
        return new Titulo
        {
            Tipo = tipo, Favorecido = favorecido, Descricao = descricao, Observacao = observacao, DataEmissao = emissao,
            DataVencimento = vencimento, ValorBruto = valor, Encargos = encargos, Desconto = desconto,
            MeioPagamentoId = meio.Id, ContaCorrenteId = meio.ContaCorrenteId, NotaFiscalId = notaFiscalId,
            Parcela = parcela, TotalParcelas = totalParcelas
        };
    }

    /// <summary>Títulos de um recebimento de venda: quitados quando o meio não tem prazo, previstos quando tem.</summary>
    public static Resultado<IReadOnlyList<Titulo>> DeVenda(MeioPagamento meio, decimal valor, int parcelas, DateOnly hoje,
        string favorecido, string descricao, long caixaId, long vendaId)
    {
        if (valor <= 0) return Erro.Regra("valor_invalido", "O valor do pagamento deve ser maior que zero.");
        if (parcelas < 1 || parcelas > meio.MaxParcelas)
            return Erro.Regra("parcelas_invalidas", $"{meio.Descricao} aceita até {meio.MaxParcelas} parcela(s).");
        if (valor < parcelas * 0.01m) return Erro.Regra("parcelas_invalidas", "Valor insuficiente para a quantidade de parcelas.");

        var titulos = Dinheiro.Parcelar(valor, parcelas).Select((v, i) =>
        {
            var titulo = new Titulo
            {
                Tipo = TipoTitulo.RECEBER, Favorecido = favorecido, Descricao = descricao, DataEmissao = hoje,
                DataVencimento = hoje.AddDays(meio.PrazoRecebimento * (i + 1)), Parcela = i + 1, TotalParcelas = parcelas,
                ValorBruto = v, TaxaCartao = Dinheiro.Arredondar(v * meio.Taxa / 100), MeioPagamentoId = meio.Id,
                ContaCorrenteId = meio.ContaCorrenteId, CaixaId = caixaId, VendaId = vendaId
            };
            if (meio.PrazoRecebimento == 0) titulo.Liquidar(hoje, v);
            return titulo;
        }).ToList();
        return titulos;
    }

    /// <summary>Suprimento (receber) ou sangria (pagar): nasce quitado no caixa.</summary>
    public static Titulo DeCaixa(TipoMovimentoCaixa movimento, decimal valor, string descricao, DateOnly hoje, long meioId, long contaId, long caixaId)
    {
        var titulo = new Titulo
        {
            Tipo = movimento == TipoMovimentoCaixa.SUPRIMENTO ? TipoTitulo.RECEBER : TipoTitulo.PAGAR,
            Favorecido = "Caixa", Descricao = $"{(movimento == TipoMovimentoCaixa.SUPRIMENTO ? "Suprimento" : "Sangria")}: {descricao}",
            DataEmissao = hoje, DataVencimento = hoje, ValorBruto = valor, MeioPagamentoId = meioId, ContaCorrenteId = contaId, CaixaId = caixaId
        };
        titulo.Liquidar(hoje, valor);
        return titulo;
    }

    /// <summary>
    /// Quitação integral. Como pede a ERS, pagar menos que o devido exige que a diferença
    /// esteja no campo de desconto, e pagar mais, no de acréscimo.
    /// </summary>
    public Resultado<Nada> Quitar(DateOnly data, decimal valorPago, decimal desconto, decimal acrescimo, string? observacao)
    {
        if (Status != StatusTitulo.ABERTO) return Erro.Regra("titulo_nao_aberto", "Só títulos em aberto podem ser quitados.");
        if (data < DataEmissao) return Erro.Regra("data_invalida", "A data de pagamento é anterior à emissão do título.");
        if (desconto < 0 || acrescimo < 0 || valorPago <= 0) return Erro.Regra("valor_invalido", "Informe valores válidos para a quitação.");
        var devido = ValorBruto + Encargos + acrescimo - desconto;
        if (devido <= 0) return Erro.Regra("desconto_invalido", "O desconto deve ser menor que o valor do título.");
        if (valorPago < devido)
            return Erro.Regra("valor_divergente", $"O valor pago é menor que o devido (R$ {devido:N2}). Lance a diferença no campo desconto.");
        if (valorPago > devido)
            return Erro.Regra("valor_divergente", $"O valor pago é maior que o devido (R$ {devido:N2}). Lance a diferença no campo acréscimo.");
        (Desconto, Acrescimo) = (desconto, acrescimo);
        if (!string.IsNullOrWhiteSpace(observacao)) Observacao = observacao;
        Liquidar(data, valorPago);
        return Nada.Valor;
    }

    /// <summary>Volta a ficar em aberto quando a conciliação que o quitou é desfeita.</summary>
    public Resultado<Nada> DesfazerQuitacao(decimal descontoAnterior, decimal acrescimoAnterior)
    {
        if (Status != StatusTitulo.QUITADO) return Erro.Regra("titulo_nao_quitado", "O título não está quitado.");
        (Status, DataPagamento, ValorPago, Desconto, Acrescimo) = (StatusTitulo.ABERTO, null, null, descontoAnterior, acrescimoAnterior);
        return Nada.Valor;
    }

    public Resultado<Nada> Cancelar()
    {
        if (Status != StatusTitulo.ABERTO) return Erro.Regra("titulo_nao_aberto", "Só títulos em aberto podem ser cancelados.");
        if (VendaId is not null) return Erro.Regra("titulo_de_venda", "Este título é o recebimento de uma venda e não pode ser cancelado aqui.");
        Status = StatusTitulo.CANCELADO;
        return Nada.Valor;
    }

    private void Liquidar(DateOnly data, decimal valor) => (Status, DataPagamento, ValorPago) = (StatusTitulo.QUITADO, data, valor);
}
