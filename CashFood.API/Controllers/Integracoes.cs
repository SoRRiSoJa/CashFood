using CashFood.API.Comum;
using CashFood.Application.Comum;
using CashFood.Application.Financeiro;
using CashFood.Application.Notas;
using CashFood.Domain.Comum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CashFood.API.Controllers;

/// <summary>RF_F39 e RF_B11: notas emitidas contra o CNPJ, buscadas na SEFAZ.</summary>
// Fechar a página não interrompe a consulta: o que a SEFAZ entregou precisa ser gravado antes da próxima.
[Authorize(Roles = Perfis.Gerencia)]
public sealed class SefazController(ISender m) : ApiController(m)
{
    /// <summary>Certificado, ambiente e horário da próxima consulta permitida.</summary>
    [HttpGet] public Task<ActionResult<SituacaoSefaz>> Situacao(CancellationToken ct) => Enviar(new ObterSituacaoSefaz(), ct);
    /// <summary>Notas já recebidas da fila. A busca aceita número, fornecedor, CNPJ ou chave.</summary>
    [HttpGet("notas")] public Task<ActionResult<Pagina<NotaDestinada>>> Notas(string? busca, CancellationToken ct, bool todas = false, int pagina = 1, int tamanho = 50) =>
        Enviar(new ListarNotasDestinadas(busca, todas, Pagina(pagina, tamanho)), ct);
    /// <summary>Consulta a fila agora. A SEFAZ aceita uma consulta por hora depois que a fila termina.</summary>
    [HttpPost("sincronizar")] public Task<ActionResult<int>> Sincronizar() => Enviar(new SincronizarSefaz(), CancellationToken.None);
    /// <summary>Busca o XML pela chave. Com ciencia=true, registra antes a Ciência da Operação.</summary>
    [HttpPost("notas/{chave}/baixar")] public Task<ActionResult<NotaBaixada>> Baixar(string chave, bool ciencia = false) => Enviar(new BaixarNota(chave, ciencia), CancellationToken.None);

    [HttpPut("certificado"), Authorize(Roles = Perfis.Administracao), RequestSizeLimit(EnviarCertificadoValidator.TamanhoMaximo * 2)]
    public async Task<ActionResult<DadosCertificado>> EnviarCertificado(IFormFile arquivo, [FromForm] string? senha, CancellationToken ct) =>
        await Enviar(new EnviarCertificado(await arquivo.BytesAsync(ct), senha ?? ""), ct);
    [HttpDelete("certificado"), Authorize(Roles = Perfis.Administracao)] public Task<ActionResult<Nada>> RemoverCertificado(CancellationToken ct) => Enviar(new RemoverCertificado(), ct);
}

/// <summary>RF_F27: conciliação do extrato bancário (OFX).</summary>
[Authorize(Roles = Perfis.Gerencia)]
public sealed class ConciliacaoController(ISender m) : ApiController(m)
{
    /// <summary>Linhas do extrato de uma conta. As pendentes trazem os títulos sugeridos.</summary>
    [HttpGet] public Task<ActionResult<PainelConciliacao>> Painel(long contaId, CancellationToken ct, StatusExtrato status = StatusExtrato.PENDENTE) => Enviar(new ObterConciliacao(contaId, status), ct);
    /// <summary>Importa um arquivo OFX. Linhas já importadas são reconhecidas e não se repetem.</summary>
    [HttpPost("extratos"), RequestSizeLimit(ImportarExtratoValidator.TamanhoMaximo * 2)]
    public async Task<ActionResult<ResultadoImportacao>> Importar(IFormFile arquivo, [FromForm] long contaId, CancellationToken ct) =>
        await Enviar(new ImportarExtrato(contaId, arquivo.FileName, await arquivo.BytesAsync(ct)), ct);
    [HttpPost] public Task<ActionResult<int>> Conciliar(Conciliar c, CancellationToken ct) => Enviar(c, ct);
    /// <summary>Uma linha pendente, com os títulos que podem corresponder a ela.</summary>
    [HttpGet("{id:long}")] public Task<ActionResult<DetalheConciliacao>> Linha(long id, string? busca, CancellationToken ct) => Enviar(new ObterLinhaExtrato(id, busca), ct);
    [HttpPost("{id:long}/lancar")] public Task<ActionResult<Nada>> Lancar(long id, LancarDoExtrato c, CancellationToken ct) => Enviar(c with { LancamentoId = id }, ct);
    [HttpPost("{id:long}/ignorar")] public Task<ActionResult<Nada>> Ignorar(long id, CancellationToken ct) => Enviar(new IgnorarExtrato(id), ct);
    /// <summary>Volta a linha para pendente e reabre ou apaga o que a conciliação quitou ou criou.</summary>
    [HttpPost("{id:long}/desfazer")] public Task<ActionResult<Nada>> Desfazer(long id, CancellationToken ct) => Enviar(new DesfazerConciliacao(id), ct);
}

internal static class ArquivoExtensoes
{
    public static async Task<byte[]> BytesAsync(this IFormFile arquivo, CancellationToken ct)
    {
        using var memoria = new MemoryStream();
        await arquivo.CopyToAsync(memoria, ct);
        return memoria.ToArray();
    }
}
