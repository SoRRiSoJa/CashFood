namespace CashFood.Application.Notas;

/// <summary>Conteúdo relevante de uma NF-e (modelo 55, leiaute 4.00).</summary>
public sealed record NfeDocumento(
    string Chave, string Numero, string Serie, DateOnly DataEmissao, NfeEmitente Emitente, string? DestinatarioDocumento,
    decimal BaseIcms, decimal ValorIcms, decimal BaseIcmsSt, decimal ValorIcmsSt, decimal ValorIpi, decimal OutrasDespesas,
    decimal Desconto, decimal ValorProdutos, decimal ValorNota, string? InformacoesComplementares,
    bool Autorizada, bool SemPagamento, IReadOnlyList<NfeItem> Itens, IReadOnlyList<ParcelaNota> Duplicatas);

public sealed record NfeEmitente(string Documento, string RazaoSocial, string? NomeFantasia, string? InscricaoEstadual, string? Endereco,
    string? Numero, string? Complemento, string? Bairro, string? Cep, int? CidadeId, string? Telefone);

public sealed record NfeItem(int Numero, string Codigo, string? Gtin, string Descricao, string? Ncm, string? Cest, string Cfop,
    string UnidadeCompra, decimal Quantidade, decimal PrecoUnitario, decimal ValorProdutos, string? UnidadeTributavel, decimal QuantidadeTributavel,
    decimal ValorIpi, decimal ValorIcmsSt, decimal OutrasDespesas, decimal Desconto);

public sealed record ParcelaNota(DateOnly Vencimento, decimal Valor);

public interface INfeLeitor
{
    Resultado<NfeDocumento> Ler(string xml);
}
