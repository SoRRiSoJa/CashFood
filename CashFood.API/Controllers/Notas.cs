using System.Text;
using CashFood.Application.Notas;
using CashFood.API.Comum;
using CashFood.Application.Comum;
using CashFood.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.API.Controllers;

/// <summary>RF_F8 e RF_F30.</summary>
[Route("api/v1/notas"), Authorize(Roles = Perfis.Gerencia)]
public sealed class NotasController(ISender m) : ApiController(m)
{
    [HttpGet] public Task<ActionResult<Pagina<NotaResumo>>> Listar(string? busca, DateOnly? de, DateOnly? ate, CancellationToken ct, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarNotas(busca, de, ate, Pagina(pagina, tamanho)), ct);
    [HttpGet("{id:long}")] public Task<ActionResult<NotaDto>> Obter(long id, CancellationToken ct) => Enviar(new ObterNota(id), ct);
    [HttpPost] public Task<ActionResult<long>> Receber(ReceberNota c, CancellationToken ct) => Enviar(c, ct);

    /// <summary>Guarda o XML da NF-e e devolve o id da importação. Reenviar uma nota pendente devolve o mesmo id.</summary>
    [HttpPost("importacoes"), RequestSizeLimit(ReceberXmlValidator.TamanhoMaximo * 2)]
    public async Task<ActionResult<Guid>> EnviarXml(IFormFile arquivo, CancellationToken ct)
    {
        if (arquivo.Length > ReceberXmlValidator.TamanhoMaximo) return Falha(Erro.Regra("arquivo_grande", "O arquivo passa de 2 MB."));
        using var memoria = new MemoryStream();
        await arquivo.CopyToAsync(memoria, ct);
        return await Enviar(new ReceberXml(Decodificar(memoria.ToArray())), ct);
    }

    [HttpGet("importacoes")] public Task<ActionResult<IReadOnlyList<ImportacaoResumo>>> Pendentes(CancellationToken ct) => Enviar(new ListarImportacoesPendentes(), ct);

    /// <summary>Lê o XML guardado e sugere produto e conversão para cada item.</summary>
    [HttpGet("importacoes/{id:guid}")] public Task<ActionResult<PreviaImportacao>> Previa(Guid id, CancellationToken ct) => Enviar(new ObterPreviaImportacao(id), ct);

    /// <summary>Dá entrada no estoque e gera as contas a pagar.</summary>
    [HttpPost("importacoes/{id:guid}/confirmar")] public Task<ActionResult<long>> Confirmar(Guid id, ConfirmarImportacao c, CancellationToken ct) => Enviar(c with { Id = id }, ct);
    [HttpDelete("importacoes/{id:guid}")] public Task<ActionResult<Nada>> Descartar(Guid id, CancellationToken ct) => Enviar(new DescartarImportacao(id), ct);

    // A NF-e é UTF-8 por norma, mas alguns emissores gravam o arquivo em ISO-8859-1 e declaram isso no prólogo.
    private static string Decodificar(byte[] bytes)
    {
        var prologo = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 100)).ToLowerInvariant();
        var latin1 = prologo.Contains("encoding=\"iso-8859-1\"") || prologo.Contains("encoding='iso-8859-1'") || prologo.Contains("windows-1252");
        using var leitor = new StreamReader(new MemoryStream(bytes), latin1 ? Encoding.Latin1 : Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return leitor.ReadToEnd();
    }
}
