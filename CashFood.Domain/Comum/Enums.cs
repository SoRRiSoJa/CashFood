namespace CashFood.Domain.Comum;

// Os nomes são gravados no banco em maiúsculas (ver CHECKs em Sql/migrations).
#pragma warning disable CA1707
public enum NivelAcesso { ADMINISTRADOR, GERENTE, ATENDENTE }
public enum TipoProduto { INSUMO, MERCADORIA, PRE_PREPARO, FICHA_TECNICA, COMBO }
public enum SituacaoTributaria { NAO_INCIDENTE, SERVICO, SUBSTITUICAO_TRIBUTARIA, ISENTO, TRIBUTADO }
public enum Sexo { FEMININO, MASCULINO }
public enum TipoMeioPagamento { DINHEIRO, PIX, CARTAO_DEBITO, CARTAO_CREDITO, CHEQUE }
public enum TipoTitulo { PAGAR, RECEBER }
public enum StatusTitulo { ABERTO, QUITADO, CANCELADO }
public enum StatusVenda { ABERTA, FECHADA, CANCELADA }
public enum TipoMovimentoCaixa { SANGRIA, SUPRIMENTO }
public enum TipoMovimentoEstoque { ENTRADA, SAIDA }
public enum OrigemMovimento { COMPRA, PRODUCAO, VENDA, ESTORNO, AJUSTE }
public enum SituacaoNfe { AUTORIZADA, DENEGADA, CANCELADA }
public enum StatusExtrato { PENDENTE, CONCILIADO, IGNORADO }
#pragma warning restore CA1707
