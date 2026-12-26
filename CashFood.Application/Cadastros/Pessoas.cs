namespace CashFood.Application.Cadastros;

public sealed class TelefoneDto
{
    public string Ddd { get; init; } = "";
    public string Numero { get; init; } = "";
    public string? Operadora { get; init; }
}

/// <summary>Dados comuns a cliente, fornecedor e funcionário.</summary>
public sealed class PessoaDados
{
    public string Nome { get; init; } = "";
    public string? NomeFantasia { get; init; }
    public string? Documento { get; init; }
    /// <summary>Só no contrato de trabalho, como sexo e nascimento: para cliente e fornecedor não há por que pedir.</summary>
    public string? Rg { get; set; }
    public string? InscricaoEstadual { get; init; }
    public Sexo? Sexo { get; set; }
    public DateOnly? DataNascimento { get; set; }
    public string? Endereco { get; init; }
    public string? Numero { get; init; }
    public string? Complemento { get; init; }
    public string? Bairro { get; init; }
    public string? Cep { get; init; }
    public int? CidadeId { get; init; }
    public string? Uf { get; init; }
    public string? Email { get; init; }
    // List, e não []: o binder de formulários preenche a coleção existente e ignora um array vazio.
    public IReadOnlyList<TelefoneDto> Telefones { get; set; } = new List<TelefoneDto>();
}

public enum Papel { CLIENTE, FORNECEDOR }

public sealed class PessoaResumo
{
    public long Id { get; init; }
    public string Nome { get; init; } = "";
    public string? NomeFantasia { get; init; }
    public string? Documento { get; init; }
    public string? Email { get; init; }
    public string? Telefone { get; init; }
    public string? Cidade { get; init; }
    public bool Ativo { get; init; }
}

public sealed record ParceiroDto(long Id, PessoaDados Pessoa, string? Observacao, bool Ativo);

public sealed class DadosTrabalhistas
{
    public string? Ctps { get; init; }
    public decimal SalarioInicial { get; init; }
    public decimal SalarioAtual { get; init; }
    public decimal ValeRefeicaoDia { get; init; }
    public decimal ValeTransporteDia { get; init; }
    public DateOnly DataAdmissao { get; init; }
    public DateOnly? DataDemissao { get; init; }
}

public sealed record FuncionarioDto(long Id, PessoaDados Pessoa, DadosTrabalhistas Contrato, bool Ativo);

public interface IPessoaRepository
{
    Task<Pagina<PessoaResumo>> ListarParceirosAsync(Papel papel, string? busca, bool incluirInativos, Paginacao pagina, CancellationToken ct);
    Task<ParceiroDto?> ObterParceiroAsync(Papel papel, long id, CancellationToken ct);
    Task<long?> IdPorDocumentoAsync(string documento, CancellationToken ct);
    Task<bool> TemPapelAsync(Papel papel, long id, CancellationToken ct);
    Task<bool> EhFuncionarioAsync(long id, CancellationToken ct);
    Task<long> SalvarPessoaAsync(long? id, PessoaDados pessoa, CancellationToken ct, bool trabalhista = false);
    Task SalvarParceiroAsync(Papel papel, long pessoaId, string? observacao, CancellationToken ct);
    Task<Pagina<PessoaResumo>> ListarFuncionariosAsync(string? busca, bool incluirInativos, Paginacao pagina, CancellationToken ct);
    Task<FuncionarioDto?> ObterFuncionarioAsync(long id, CancellationToken ct);
    Task SalvarFuncionarioAsync(long pessoaId, DadosTrabalhistas contrato, CancellationToken ct);
}

public sealed class PessoaDadosValidator : AbstractValidator<PessoaDados>
{
    public PessoaDadosValidator()
    {
        RuleFor(p => p.Nome).NotEmpty().Length(2, 150);
        RuleFor(p => p.NomeFantasia).MaximumLength(150);
        RuleFor(p => p.Documento).Must(Documento.Valido).When(p => !string.IsNullOrWhiteSpace(p.Documento))
            .WithMessage("CPF ou CNPJ inválido.");
        RuleFor(p => p.Email).EmailAddress().MaximumLength(150).When(p => !string.IsNullOrWhiteSpace(p.Email));
        RuleFor(p => p.Cep).Must(c => Documento.SoDigitos(c)?.Length == 8).When(p => !string.IsNullOrWhiteSpace(p.Cep))
            .WithMessage("O CEP deve ter 8 dígitos.");
        RuleFor(p => p.Rg).MaximumLength(20);
        RuleFor(p => p.InscricaoEstadual).MaximumLength(20);
        RuleFor(p => p.Endereco).MaximumLength(150);
        RuleFor(p => p.Numero).MaximumLength(10);
        RuleFor(p => p.Complemento).MaximumLength(80);
        RuleFor(p => p.Bairro).MaximumLength(80);
        RuleFor(p => p.DataNascimento).LessThan(DateOnly.FromDateTime(DateTime.Today)).When(p => p.DataNascimento is not null);
        RuleForEach(p => p.Telefones).ChildRules(t =>
        {
            t.RuleFor(x => x.Ddd).Matches("^[1-9][0-9]$").WithMessage("DDD inválido.");
            t.RuleFor(x => x.Numero).Must(n => Documento.SoDigitos(n)?.Length is 8 or 9).WithMessage("O telefone deve ter 8 ou 9 dígitos.");
            t.RuleFor(x => x.Operadora).MaximumLength(20);
        });
    }
}

public sealed record ListarParceiros(Papel Papel, string? Busca, bool IncluirInativos, Paginacao Pagina) : IQuery<Pagina<PessoaResumo>>;
public sealed record ObterParceiro(Papel Papel, long Id) : IQuery<ParceiroDto>;
public sealed record SalvarParceiro(Papel Papel, long? Id, PessoaDados Pessoa, string? Observacao) : ICommand<long>;
public sealed record ListarFuncionarios(string? Busca, bool IncluirInativos, Paginacao Pagina) : IQuery<Pagina<PessoaResumo>>;
public sealed record ObterFuncionario(long Id) : IQuery<FuncionarioDto>;
public sealed record SalvarFuncionario(long? Id, PessoaDados Pessoa, DadosTrabalhistas Contrato) : ICommand<long>;

public sealed class SalvarParceiroValidator : AbstractValidator<SalvarParceiro>
{
    public SalvarParceiroValidator()
    {
        RuleFor(c => c.Pessoa).NotNull().SetValidator(new PessoaDadosValidator());
        RuleFor(c => c.Pessoa.Documento).NotEmpty().WithMessage("Informe o CNPJ ou CPF do fornecedor.").When(c => c.Papel == Papel.FORNECEDOR && c.Pessoa is not null);
    }
}

public sealed class SalvarFuncionarioValidator : AbstractValidator<SalvarFuncionario>
{
    public SalvarFuncionarioValidator()
    {
        RuleFor(c => c.Pessoa).NotNull().SetValidator(new PessoaDadosValidator());
        RuleFor(c => c.Contrato).NotNull().ChildRules(t =>
        {
            t.RuleFor(x => x.Ctps).MaximumLength(20);
            t.RuleFor(x => x.SalarioInicial).GreaterThanOrEqualTo(0);
            t.RuleFor(x => x.SalarioAtual).GreaterThanOrEqualTo(0);
            t.RuleFor(x => x.ValeRefeicaoDia).GreaterThanOrEqualTo(0);
            t.RuleFor(x => x.ValeTransporteDia).GreaterThanOrEqualTo(0);
            t.RuleFor(x => x.DataAdmissao).NotEmpty();
            t.RuleFor(x => x.DataDemissao).GreaterThanOrEqualTo(x => x.DataAdmissao).When(x => x.DataDemissao is not null);
        });
    }
}

public sealed class PessoaHandlers(IPessoaRepository pessoas) :
    IRequestHandler<ListarParceiros, Resultado<Pagina<PessoaResumo>>>,
    IRequestHandler<ObterParceiro, Resultado<ParceiroDto>>,
    IRequestHandler<SalvarParceiro, Resultado<long>>,
    IRequestHandler<ListarFuncionarios, Resultado<Pagina<PessoaResumo>>>,
    IRequestHandler<ObterFuncionario, Resultado<FuncionarioDto>>,
    IRequestHandler<SalvarFuncionario, Resultado<long>>
{
    public async Task<Resultado<Pagina<PessoaResumo>>> Handle(ListarParceiros q, CancellationToken ct) =>
        await pessoas.ListarParceirosAsync(q.Papel, q.Busca, q.IncluirInativos, q.Pagina, ct);

    public async Task<Resultado<ParceiroDto>> Handle(ObterParceiro q, CancellationToken ct) =>
        await pessoas.ObterParceiroAsync(q.Papel, q.Id, ct) is { } p ? p : Erro.NaoEncontrado(Nome(q.Papel));

    public async Task<Resultado<long>> Handle(SalvarParceiro c, CancellationToken ct)
    {
        if (c.Id is { } id && !await pessoas.TemPapelAsync(c.Papel, id, ct)) return Erro.NaoEncontrado(Nome(c.Papel));
        var pessoa = await ResolverPessoaAsync(c.Id, c.Pessoa, p => pessoas.TemPapelAsync(c.Papel, p, ct), false, ct);
        if (!pessoa.Sucesso) return pessoa;
        await pessoas.SalvarParceiroAsync(c.Papel, pessoa.Valor, c.Observacao, ct);
        return pessoa;
    }

    public async Task<Resultado<Pagina<PessoaResumo>>> Handle(ListarFuncionarios q, CancellationToken ct) =>
        await pessoas.ListarFuncionariosAsync(q.Busca, q.IncluirInativos, q.Pagina, ct);

    public async Task<Resultado<FuncionarioDto>> Handle(ObterFuncionario q, CancellationToken ct) =>
        await pessoas.ObterFuncionarioAsync(q.Id, ct) is { } f ? f : Erro.NaoEncontrado("Funcionário");

    public async Task<Resultado<long>> Handle(SalvarFuncionario c, CancellationToken ct)
    {
        if (c.Id is { } id && !await pessoas.EhFuncionarioAsync(id, ct)) return Erro.NaoEncontrado("Funcionário");
        var pessoa = await ResolverPessoaAsync(c.Id, c.Pessoa, p => pessoas.EhFuncionarioAsync(p, ct), true, ct);
        if (!pessoa.Sucesso) return pessoa;
        await pessoas.SalvarFuncionarioAsync(pessoa.Valor, c.Contrato, ct);
        return pessoa;
    }

    // Um documento já cadastrado com outro papel (ex.: cliente que vira fornecedor) reaproveita a pessoa.
    private async Task<Resultado<long>> ResolverPessoaAsync(long? id, PessoaDados dados, Func<long, Task<bool>> jaTemPapel, bool trabalhista, CancellationToken ct)
    {
        var documento = Documento.Normalizar(dados.Documento);
        if (documento is not null && await pessoas.IdPorDocumentoAsync(documento, ct) is { } existente && existente != id)
        {
            if (id is not null || await jaTemPapel(existente))
                return Erro.Conflito("documento_em_uso", "Já existe um cadastro com este CPF ou CNPJ.");
            id = existente;
        }
        return await pessoas.SalvarPessoaAsync(id, dados, ct, trabalhista);
    }

    private static string Nome(Papel papel) => papel == Papel.CLIENTE ? "Cliente" : "Fornecedor";
}
