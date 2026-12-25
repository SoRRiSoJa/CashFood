using CashFood.Application.Cadastros;

namespace CashFood.Application.Notas;

// A SEFAZ não localiza nota pelo número: só pela chave de acesso ou pela fila (NSU) das notas emitidas contra o CNPJ.
// O CashFood percorre a fila de hora em hora e guarda os resumos; a busca por número é feita nessa lista.

#pragma warning disable CA1707
public enum AmbienteSefaz { PRODUCAO, HOMOLOGACAO }
#pragma warning restore CA1707

public sealed record DadosCertificado(string Titular, string Documento, DateTimeOffset ValidoAte);

public interface ICertificadoServico
{
    /// <summary>Confere a senha e lê titular, CNPJ e validade de um certificado A1 (PFX ou P12).</summary>
    Resultado<DadosCertificado> Ler(byte[] pfx, string senha);
    byte[] Cifrar(byte[] pfx, string senha);
}

public sealed class CertificadoGuardado
{
    public string Titular { get; init; } = "";
    public string Documento { get; init; } = "";
    public DateTime ValidoAte { get; init; }
    public DateTime EnviadoEm { get; init; }
    public byte[] Conteudo { get; init; } = [];
}

/// <summary>Quem consulta: certificado cifrado, CNPJ completo do estabelecimento e código IBGE do estado, se conhecido.</summary>
public sealed record InteressadoSefaz(byte[] Certificado, string Cnpj, int? CodigoUf);

public enum TipoDocumentoSefaz { RESUMO, NOTA, CANCELAMENTO, OUTRO }

public sealed record ResumoNfe(string Chave, string EmitenteDocumento, string Emitente, DateOnly DataEmissao, decimal Valor, SituacaoNfe Situacao)
{
    // Série e número fazem parte da chave: posições 23 a 25 e 26 a 34.
    public string Serie => Chave[22..25].TrimStart('0') is { Length: > 0 } s ? s : "0";
    public string Numero => Chave[25..34].TrimStart('0');
}

public sealed record DocumentoSefaz(TipoDocumentoSefaz Tipo, string? Chave, ResumoNfe? Resumo, string Xml);

/// <summary>Resposta da distribuição. 137: nada novo; 138: há documentos; 656: consumo indevido; as demais são rejeições.</summary>
public sealed record RespostaSefaz(int Situacao, string Motivo, long? UltNsu, long? MaxNsu, IReadOnlyList<DocumentoSefaz> Documentos)
{
    public const int NadaNovo = 137, Localizado = 138, ConsumoIndevido = 656, Cancelada = 653;
}

public interface ISefazCliente
{
    AmbienteSefaz Ambiente { get; }
    TimeSpan EsperaAposCiencia { get; }
    Task<Resultado<RespostaSefaz>> ConsultarFilaAsync(InteressadoSefaz quem, long ultNsu, CancellationToken ct);
    Task<Resultado<RespostaSefaz>> ConsultarChaveAsync(InteressadoSefaz quem, string chave, CancellationToken ct);
    /// <summary>Registra o evento 210210, Ciência da Operação.</summary>
    Task<Resultado<Nada>> DarCienciaAsync(InteressadoSefaz quem, string chave, CancellationToken ct);
}

public sealed class NotaDestinada
{
    public string ChaveAcesso { get; init; } = "";
    public string EmitenteDocumento { get; init; } = "";
    public string Emitente { get; init; } = "";
    public string NumeroNota { get; init; } = "";
    public string Serie { get; init; } = "";
    public DateOnly DataEmissao { get; init; }
    public decimal ValorTotal { get; init; }
    public SituacaoNfe Situacao { get; init; }
    public DateTime? CienciaEm { get; init; }
    public bool TemXml { get; init; }
    public Guid? ImportacaoId { get; init; }
    public long? NotaFiscalId { get; init; }
}

public sealed class SincroniaSefaz
{
    public DateTime? UltimaConsulta { get; init; }
    public DateTime ProximaConsulta { get; init; }
    public DateTime? BloqueadoAte { get; init; }
    public string? Situacao { get; init; }
}

public sealed record SituacaoSefaz(AmbienteSefaz Ambiente, bool CnpjInformado, string? Titular, string? Documento, DateTime? ValidoAte, DateTime? EnviadoEm, SincroniaSefaz Sincronia)
{
    public bool TemCertificado => Titular is not null;
}

/// <summary>Com o XML em mãos, traz a importação pronta para conferir. Sem ele, traz só o resumo.</summary>
public sealed record NotaBaixada(Guid? ImportacaoId, NotaDestinada? Nota);

public interface ISefazRepository
{
    Task<CertificadoGuardado?> CertificadoAsync(CancellationToken ct);
    Task SalvarCertificadoAsync(DadosCertificado dados, byte[] conteudo, CancellationToken ct);
    Task<bool> RemoverCertificadoAsync(CancellationToken ct);

    Task<SincroniaSefaz> SincroniaAsync(CancellationToken ct);
    /// <summary>Último NSU, se já puder consultar. Reserva a próxima hora na mesma instrução: só uma chamada passa.</summary>
    Task<long?> ReservarConsultaAsync(string documento, AmbienteSefaz ambiente, CancellationToken ct);
    Task RegistrarConsultaAsync(long ultNsu, TimeSpan proxima, string situacao, CancellationToken ct);
    Task BloquearAsync(TimeSpan tempo, CancellationToken ct);
    /// <summary>Conta uma consulta por chave. Falso quando o limite da hora acabou.</summary>
    Task<bool> ReservarChaveAsync(int limitePorHora, CancellationToken ct);

    Task GuardarResumoAsync(ResumoNfe resumo, CancellationToken ct);
    Task GuardarNotaAsync(NfeDocumento nota, string xml, CancellationToken ct);
    Task MarcarCanceladaAsync(string chave, CancellationToken ct);
    Task MarcarCienciaAsync(string chave, CancellationToken ct);
    Task<bool> CanceladaAsync(string chave, CancellationToken ct);
    Task<NotaDestinada?> NotaAsync(string chave, CancellationToken ct);
    Task<string?> XmlAsync(string chave, CancellationToken ct);
    Task<Pagina<NotaDestinada>> ListarAsync(string? busca, bool todas, Paginacao pagina, CancellationToken ct);
}

// ---------------------------------------------------------------- certificado

public sealed record EnviarCertificado(byte[] Arquivo, string Senha) : ICommand<DadosCertificado>
{
    public override string ToString() => "EnviarCertificado { }";
}
public sealed record RemoverCertificado : ICommand<Nada>;

public sealed class EnviarCertificadoValidator : AbstractValidator<EnviarCertificado>
{
    public const int TamanhoMaximo = 100_000;
    public EnviarCertificadoValidator() => RuleFor(c => c.Arquivo).NotEmpty().WithMessage("Escolha o arquivo do certificado.")
        .Must(a => a is null || a.Length <= TamanhoMaximo).WithMessage("O arquivo é grande demais para um certificado A1.");
}

// ---------------------------------------------------------------- fila e download

// As consultas à SEFAZ não são ICommand de propósito: uma transação ficaria aberta durante a espera da rede.
public sealed record ObterSituacaoSefaz : IQuery<SituacaoSefaz>;
public sealed record ListarNotasDestinadas(string? Busca, bool Todas, Paginacao Pagina) : IQuery<Pagina<NotaDestinada>>;
public sealed record SincronizarSefaz : IRequest<Resultado<int>>;
/// <summary>Busca a nota pela chave. A ciência da operação é um registro fiscal: só é feita quando a pessoa pede.</summary>
public sealed record BaixarNota(string Chave, bool DarCiencia = false) : IRequest<Resultado<NotaBaixada>>;

public sealed class SefazServico(ISefazRepository repo, ISefazCliente sefaz, ICadastroRepository cadastros, INfeLeitor leitor, IRelogio relogio)
{
    // A SEFAZ pede uma hora entre consultas sem novidade; o minuto a mais cobre diferença de relógio.
    private static readonly TimeSpan UmaHora = TimeSpan.FromMinutes(61), AposFalha = TimeSpan.FromMinutes(5);
    private const int LotesPorVez = 5;

    public async Task<Resultado<InteressadoSefaz>> InteressadoAsync(CancellationToken ct)
    {
        if (await repo.CertificadoAsync(ct) is not { } certificado)
            return Erro.Regra("sem_certificado", "O certificado digital ainda não foi enviado. O administrador faz isso em Ajustes, na aba Certificado.");
        if (certificado.ValidoAte <= relogio.Agora.UtcDateTime) return Erro.Regra("certificado_vencido", $"O certificado digital venceu em {certificado.ValidoAte:dd/MM/yyyy}. Envie o novo em Ajustes.");
        var casa = await cadastros.ParametrosAsync(ct);
        if (!Documento.MesmaEmpresa(casa.Cnpj, certificado.Documento))
            return Erro.Regra("cnpj_divergente", "O certificado digital não é do CNPJ cadastrado em Estabelecimento.");
        return new InteressadoSefaz(certificado.Conteudo, casa.Cnpj!, casa.CidadeId / 100_000);
    }

    /// <summary>Percorre a fila a partir do último NSU. Devolve quantos documentos chegaram.</summary>
    public async Task<Resultado<int>> SincronizarAsync(CancellationToken ct)
    {
        var quem = await InteressadoAsync(ct);
        if (!quem.Sucesso) return quem.Erro!;
        if (await repo.ReservarConsultaAsync(quem.Valor.Cnpj, sefaz.Ambiente, ct) is not { } ultNsu)
        {
            var proxima = new DateTimeOffset((await repo.SincroniaAsync(ct)).ProximaConsulta.ToUniversalTime()).ToOffset(relogio.Agora.Offset);
            return Erro.Regra("aguardar_sefaz", $"A SEFAZ aceita uma consulta por hora. A próxima será às {proxima:HH:mm}.");
        }

        var recebidos = 0;
        for (var lote = 1; ; lote++)
        {
            var consulta = await sefaz.ConsultarFilaAsync(quem.Valor, ultNsu, ct);
            if (!consulta.Sucesso)
            {
                await repo.RegistrarConsultaAsync(ultNsu, AposFalha, consulta.Erro!.Mensagem, ct);
                return consulta.Erro;
            }
            var r = consulta.Valor;
            foreach (var documento in r.Documentos) await GuardarAsync(documento, ct);
            recebidos += r.Documentos.Count;
            // Na rejeição 656 a SEFAZ informa o NSU em que outro programa do mesmo CNPJ parou; insistir no antigo renovaria o bloqueio.
            if (r.Situacao is RespostaSefaz.NadaNovo or RespostaSefaz.Localizado or RespostaSefaz.ConsumoIndevido) ultNsu = Math.Max(ultNsu, r.UltNsu ?? 0);

            if (r.Situacao == RespostaSefaz.Localizado && ultNsu < (r.MaxNsu ?? 0))
            {
                // Ainda há fila: grava a posição e segue, ou deixa o resto para a próxima rodada do serviço.
                await repo.RegistrarConsultaAsync(ultNsu, lote < LotesPorVez ? UmaHora : TimeSpan.Zero, r.Motivo, ct);
                if (lote < LotesPorVez) continue;
                return recebidos;
            }
            await repo.RegistrarConsultaAsync(ultNsu, UmaHora, r.Motivo, ct);
            if (r.Situacao == RespostaSefaz.ConsumoIndevido) await repo.BloquearAsync(UmaHora, ct);
            return r.Situacao is RespostaSefaz.NadaNovo or RespostaSefaz.Localizado ? recebidos : Rejeicao(r);
        }
    }

    public static Erro Rejeicao(RespostaSefaz r) => Erro.Regra($"sefaz_{r.Situacao}", $"A SEFAZ recusou a consulta ({r.Situacao}): {r.Motivo}");

    /// <summary>Guarda o documento e devolve o XML quando é a nota completa.</summary>
    public async Task<string?> GuardarAsync(DocumentoSefaz d, CancellationToken ct)
    {
        switch (d.Tipo)
        {
            case TipoDocumentoSefaz.RESUMO:
                await repo.GuardarResumoAsync(d.Resumo!, ct);
                return null;
            case TipoDocumentoSefaz.CANCELAMENTO:
                await repo.MarcarCanceladaAsync(d.Chave!, ct);
                return null;
            case TipoDocumentoSefaz.NOTA when leitor.Ler(d.Xml) is { Sucesso: true } nota:
                await repo.GuardarNotaAsync(nota.Valor, d.Xml, ct);
                return d.Xml;
            default:
                return null;
        }
    }
}

public sealed class SefazHandlers(ISefazRepository repo, ISefazCliente sefaz, SefazServico servico, ICertificadoServico certificados, ICadastroRepository cadastros,
    INotaRepository notas, IRelogio relogio, IMediator mediator) :
    IRequestHandler<EnviarCertificado, Resultado<DadosCertificado>>,
    IRequestHandler<RemoverCertificado, Resultado<Nada>>,
    IRequestHandler<ObterSituacaoSefaz, Resultado<SituacaoSefaz>>,
    IRequestHandler<ListarNotasDestinadas, Resultado<Pagina<NotaDestinada>>>,
    IRequestHandler<SincronizarSefaz, Resultado<int>>,
    IRequestHandler<BaixarNota, Resultado<NotaBaixada>>
{
    // A SEFAZ bloqueia por uma hora quem passa de 20; a folga cobre outro programa no mesmo CNPJ.
    private const int ChavesPorHora = 18;

    public async Task<Resultado<DadosCertificado>> Handle(EnviarCertificado c, CancellationToken ct)
    {
        var lido = certificados.Ler(c.Arquivo, c.Senha ?? "");
        if (!lido.Sucesso) return lido;
        var dados = lido.Valor;
        if (dados.ValidoAte <= relogio.Agora) return Erro.Regra("certificado_vencido", $"Este certificado venceu em {dados.ValidoAte:dd/MM/yyyy}.");
        if ((await cadastros.ParametrosAsync(ct)).Cnpj is not { } cnpj) return Erro.Regra("sem_cnpj", "Informe antes o CNPJ na aba Estabelecimento.");
        if (!Documento.MesmaEmpresa(cnpj, dados.Documento)) return Erro.Regra("cnpj_divergente", "Este certificado não é do CNPJ cadastrado em Estabelecimento.");
        await repo.SalvarCertificadoAsync(dados, certificados.Cifrar(c.Arquivo, c.Senha ?? ""), ct);
        return dados;
    }

    public async Task<Resultado<Nada>> Handle(RemoverCertificado c, CancellationToken ct) => await repo.RemoverCertificadoAsync(ct) ? Nada.Valor : Erro.NaoEncontrado("Certificado digital");

    public async Task<Resultado<SituacaoSefaz>> Handle(ObterSituacaoSefaz q, CancellationToken ct)
    {
        var c = await repo.CertificadoAsync(ct);
        return new SituacaoSefaz(sefaz.Ambiente, (await cadastros.ParametrosAsync(ct)).Cnpj is not null, c?.Titular, c?.Documento, c?.ValidoAte, c?.EnviadoEm, await repo.SincroniaAsync(ct));
    }

    public async Task<Resultado<Pagina<NotaDestinada>>> Handle(ListarNotasDestinadas q, CancellationToken ct) => await repo.ListarAsync(q.Busca, q.Todas, q.Pagina, ct);

    public Task<Resultado<int>> Handle(SincronizarSefaz c, CancellationToken ct) => servico.SincronizarAsync(ct);

    public async Task<Resultado<NotaBaixada>> Handle(BaixarNota c, CancellationToken ct)
    {
        var chave = Documento.Normalizar(c.Chave);
        if (!Documento.ChaveNfeValida(chave)) return Erro.Regra("chave_invalida", "A chave de acesso tem 44 posições. Confira os números impressos na nota.");
        if (chave![20..22] != "55") return Erro.Regra("chave_invalida", "Esta chave não é de NF-e. Cupons (NFC-e) não dão entrada em estoque.");

        if (await notas.ImportacaoPorChaveAsync(chave, ct) is { } importacao)
            return importacao.Status == "PROCESSADA" ? Erro.Conflito("nota_ja_recebida", $"A nota {importacao.NumeroNota} de {importacao.Emitente} já foi recebida.") : new NotaBaixada(importacao.Id, null);
        if (await repo.CanceladaAsync(chave, ct)) return Erro.Regra("nfe_cancelada", "O fornecedor cancelou esta nota.");
        if (await repo.XmlAsync(chave, ct) is { } guardado) return await ConferirAsync(guardado, ct);

        var quem = await servico.InteressadoAsync(ct);
        if (!quem.Sucesso) return quem.Erro!;
        if (await PodeConsultarAsync(ct) is { } espera) return espera;

        if (c.DarCiencia && (await repo.NotaAsync(chave, ct))?.CienciaEm is null)
        {
            var ciencia = await sefaz.DarCienciaAsync(quem.Valor, chave, ct);
            if (!ciencia.Sucesso) return ciencia.Erro!;
            await repo.MarcarCienciaAsync(chave, ct);
            await Task.Delay(sefaz.EsperaAposCiencia, ct); // a liberação do XML não é imediata
        }

        var consulta = await sefaz.ConsultarChaveAsync(quem.Valor, chave, ct);
        if (!consulta.Sucesso) return consulta.Erro!;
        var r = consulta.Valor;
        if (r.Situacao == RespostaSefaz.ConsumoIndevido) await repo.BloquearAsync(TimeSpan.FromMinutes(61), ct);
        if (r.Situacao == RespostaSefaz.Cancelada) await repo.MarcarCanceladaAsync(chave, ct);
        if (r.Situacao is not (RespostaSefaz.NadaNovo or RespostaSefaz.Localizado)) return SefazServico.Rejeicao(r);

        foreach (var documento in r.Documentos)
            if (await servico.GuardarAsync(documento, ct) is { } xml) return await ConferirAsync(xml, ct);
        if (r.Documentos.Any(d => d.Tipo == TipoDocumentoSefaz.NOTA)) return Erro.Regra("nfe_invalida", "A SEFAZ entregou a nota, mas ela não serve para entrada em estoque, como uma nota de ajuste.");
        return await repo.NotaAsync(chave, ct) is { } nota
            ? new NotaBaixada(null, nota)
            : Erro.Regra("nota_nao_localizada", "A SEFAZ não localizou esta nota para o seu CNPJ. Notas com mais de 90 dias não ficam disponíveis.");
    }

    private async Task<Erro?> PodeConsultarAsync(CancellationToken ct)
    {
        if ((await repo.SincroniaAsync(ct)).BloqueadoAte is { } ate && ate.ToUniversalTime() > relogio.Agora.UtcDateTime)
            return Erro.Regra("aguardar_sefaz", "A SEFAZ bloqueou as consultas deste CNPJ por uma hora, por excesso. Tente mais tarde ou importe o XML enviado pelo fornecedor.");
        return await repo.ReservarChaveAsync(ChavesPorHora, ct) ? null
            : Erro.Regra("aguardar_sefaz", "O limite de consultas por chave desta hora acabou. Tente mais tarde ou importe o XML enviado pelo fornecedor.");
    }

    private async Task<Resultado<NotaBaixada>> ConferirAsync(string xml, CancellationToken ct)
    {
        var id = await mediator.Send(new ReceberXml(xml), ct);
        return id.Sucesso ? new NotaBaixada(id.Valor, null) : id.Erro!;
    }
}
