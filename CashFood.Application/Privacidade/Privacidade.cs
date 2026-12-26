namespace CashFood.Application.Privacidade;

public enum OperacaoPrivacidade { EXPORTACAO, ELIMINACAO, CLIENTES_INATIVOS, PRAZO_VENCIDO }

/// <summary>Quem responde pelos dados e por quanto tempo os guarda. É público.</summary>
public sealed class AvisoPrivacidade
{
    public string Loja { get; init; } = "";
    public string RazaoSocial { get; init; } = "";
    public string? Cnpj { get; init; }
    public string? Email { get; init; }
    public string? Telefone { get; init; }
    public int DiasDeEndereco { get; init; }
    public bool TemContato => !string.IsNullOrWhiteSpace(Email) || !string.IsNullOrWhiteSpace(Telefone);
}

public sealed class RegistroPrivacidade
{
    public OperacaoPrivacidade Operacao { get; init; }
    public long? PessoaId { get; init; }
    public string? Usuario { get; init; }
    public int Quantidade { get; init; }
    public DateTime CriadoEm { get; init; }
}

public sealed record PainelPrivacidade(AvisoPrivacidade Aviso, int ClientesInativos, IReadOnlyList<RegistroPrivacidade> Registros);
public sealed record DadosTitular(string Nome, string Json);

public sealed class SituacaoTitular
{
    public string Nome { get; init; } = "";
    public bool Anonimizada { get; init; }
    /// <summary>Funcionário, fornecedor ou entregador: há documento trabalhista ou fiscal que a lei manda guardar.</summary>
    public bool Contrato { get; init; }
    public bool EmAtendimento { get; init; }
}

public interface IPrivacidadeRepository
{
    Task<AvisoPrivacidade> AvisoAsync(CancellationToken ct);
    Task<SituacaoTitular?> SituacaoAsync(long pessoaId, CancellationToken ct);
    Task<string> ExportarAsync(long pessoaId, CancellationToken ct);
    /// <summary>Clientes sem compra no período e sem outro papel na casa.</summary>
    Task<long[]> ClientesInativosAsync(int meses, CancellationToken ct);
    /// <summary>Remove o que identifica a pessoa. As vendas ficam, sem dono, para as contas continuarem certas.</summary>
    Task AnonimizarAsync(long[] pessoaIds, CancellationToken ct);
    Task<int> AnonimizarEntregasAntigasAsync(CancellationToken ct);
    Task RegistrarAsync(OperacaoPrivacidade operacao, long? pessoaId, int quantidade, CancellationToken ct);
    Task<IReadOnlyList<RegistroPrivacidade>> RegistrosAsync(CancellationToken ct);
}

public sealed record ObterAvisoPrivacidade : IQuery<AvisoPrivacidade>;
public sealed record ObterPainelPrivacidade : IQuery<PainelPrivacidade>;
/// <summary>Direito de acesso (LGPD, art. 18, II). É comando porque deixa registro.</summary>
public sealed record ExportarDadosTitular(long PessoaId) : ICommand<DadosTitular>;
/// <summary>Direito de eliminação (LGPD, art. 18, IV e VI).</summary>
public sealed record EliminarDadosTitular(long PessoaId) : ICommand<Nada>;
public sealed record EliminarClientesInativos : ICommand<int>;

public sealed class PrivacidadeHandlers(IPrivacidadeRepository privacidade) :
    IRequestHandler<ObterAvisoPrivacidade, Resultado<AvisoPrivacidade>>,
    IRequestHandler<ObterPainelPrivacidade, Resultado<PainelPrivacidade>>,
    IRequestHandler<ExportarDadosTitular, Resultado<DadosTitular>>,
    IRequestHandler<EliminarDadosTitular, Resultado<Nada>>,
    IRequestHandler<EliminarClientesInativos, Resultado<int>>
{
    public const int MesesSemCompra = 24;

    public async Task<Resultado<AvisoPrivacidade>> Handle(ObterAvisoPrivacidade q, CancellationToken ct) => await privacidade.AvisoAsync(ct);

    public async Task<Resultado<PainelPrivacidade>> Handle(ObterPainelPrivacidade q, CancellationToken ct) =>
        new PainelPrivacidade(await privacidade.AvisoAsync(ct), (await privacidade.ClientesInativosAsync(MesesSemCompra, ct)).Length, await privacidade.RegistrosAsync(ct));

    public async Task<Resultado<DadosTitular>> Handle(ExportarDadosTitular c, CancellationToken ct)
    {
        if (await privacidade.SituacaoAsync(c.PessoaId, ct) is not { Anonimizada: false } s) return Erro.NaoEncontrado("Pessoa");
        await privacidade.RegistrarAsync(OperacaoPrivacidade.EXPORTACAO, c.PessoaId, 1, ct);
        return new DadosTitular(s.Nome, await privacidade.ExportarAsync(c.PessoaId, ct));
    }

    public async Task<Resultado<Nada>> Handle(EliminarDadosTitular c, CancellationToken ct)
    {
        if (await privacidade.SituacaoAsync(c.PessoaId, ct) is not { Anonimizada: false } s) return Erro.NaoEncontrado("Pessoa");
        if (s.Contrato) return Erro.Regra("guarda_obrigatoria", "Esta pessoa também é funcionária, fornecedora ou entregadora, e a lei manda guardar esses registros. Consulte a contabilidade antes de eliminar.");
        if (s.EmAtendimento) return Erro.Regra("em_atendimento", "Há uma mesa ou entrega em andamento para este cliente. Conclua antes de eliminar.");
        await privacidade.AnonimizarAsync([c.PessoaId], ct);
        await privacidade.RegistrarAsync(OperacaoPrivacidade.ELIMINACAO, c.PessoaId, 1, ct);
        return Nada.Valor;
    }

    public async Task<Resultado<int>> Handle(EliminarClientesInativos c, CancellationToken ct)
    {
        var ids = await privacidade.ClientesInativosAsync(MesesSemCompra, ct);
        if (ids.Length == 0) return 0;
        await privacidade.AnonimizarAsync(ids, ct);
        await privacidade.RegistrarAsync(OperacaoPrivacidade.CLIENTES_INATIVOS, null, ids.Length, ct);
        return ids.Length;
    }
}

/// <summary>O endereço de acompanhamento vale como senha: não pode ficar nos registros do servidor.</summary>
public static partial class CaminhoSeguro
{
    [System.Text.RegularExpressions.GeneratedRegex("[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}")]
    private static partial System.Text.RegularExpressions.Regex Token();

    public static string Mascarar(string caminho) => Token().Replace(caminho, "***");
}
