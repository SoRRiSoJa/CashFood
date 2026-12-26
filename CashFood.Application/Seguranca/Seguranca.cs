namespace CashFood.Application.Seguranca;

public interface ISenhaServico
{
    string Gerar(string senha);
    bool Conferir(string senha, string hash);
}

public interface ITokenServico
{
    (string Token, DateTimeOffset ExpiraEm) Emitir(long usuarioId, string login, NivelAcesso nivel);
}

public sealed class UsuarioCredencial
{
    public long Id { get; init; }
    public string Login { get; init; } = "";
    public string SenhaHash { get; init; } = "";
    public NivelAcesso Nivel { get; init; }
    public bool Ativo { get; init; }
}

public sealed class UsuarioDto
{
    public long Id { get; init; }
    public string Login { get; init; } = "";
    public NivelAcesso Nivel { get; init; }
    public bool Ativo { get; init; }
    public long? FuncionarioId { get; init; }
    public string? Funcionario { get; init; }
}

public interface IUsuarioRepository
{
    Task<UsuarioCredencial?> BuscarPorLoginAsync(string login, CancellationToken ct);
    Task<IReadOnlyList<UsuarioDto>> ListarAsync(CancellationToken ct);
    Task<bool> LoginEmUsoAsync(string login, long? excetoId, CancellationToken ct);
    Task<bool> FuncionarioTemUsuarioAsync(long funcionarioId, long? excetoId, CancellationToken ct);
    Task<int> ContarAdministradoresAsync(long? excetoId, CancellationToken ct);
    Task<long> InserirAsync(string login, string senhaHash, NivelAcesso nivel, long? funcionarioId, CancellationToken ct);
    /// <summary>Mantém a senha quando <paramref name="senhaHash"/> é nulo.</summary>
    Task<bool> AtualizarAsync(long id, string login, string? senhaHash, NivelAcesso nivel, long? funcionarioId, bool ativo, CancellationToken ct);
}

public sealed record SessaoDto(string Token, DateTimeOffset ExpiraEm, long UsuarioId, string Login, NivelAcesso Nivel);

public sealed record Entrar(string Login, string Senha) : IRequest<Resultado<SessaoDto>>
{
    // Evita que a senha apareça se o comando for registrado em log.
    public override string ToString() => $"Entrar {{ Login = {Login} }}";
}

public sealed class EntrarValidator : AbstractValidator<Entrar>
{
    public EntrarValidator()
    {
        RuleFor(c => c.Login).NotEmpty().MaximumLength(50);
        RuleFor(c => c.Senha).NotEmpty().MaximumLength(200);
    }
}

public sealed class EntrarHandler(IUsuarioRepository usuarios, ISenhaServico senhas, ITokenServico tokens)
    : IRequestHandler<Entrar, Resultado<SessaoDto>>
{
    private static string? _hashFicticio;

    public async Task<Resultado<SessaoDto>> Handle(Entrar c, CancellationToken ct)
    {
        var usuario = await usuarios.BuscarPorLoginAsync(c.Login.Trim(), ct);
        // Confere sempre um hash: o tempo de resposta não revela se o login existe.
        var hash = usuario?.SenhaHash ?? (_hashFicticio ??= senhas.Gerar(Guid.NewGuid().ToString()));
        if (!senhas.Conferir(c.Senha, hash) || usuario is not { Ativo: true })
            return new Erro("credenciais_invalidas", "Login ou senha incorretos.", TipoErro.NaoAutorizado);

        var (token, expiraEm) = tokens.Emitir(usuario.Id, usuario.Login, usuario.Nivel);
        return new SessaoDto(token, expiraEm, usuario.Id, usuario.Login, usuario.Nivel);
    }
}

public sealed record ListarUsuarios : IQuery<IReadOnlyList<UsuarioDto>>;

public sealed class ListarUsuariosHandler(IUsuarioRepository usuarios) : IRequestHandler<ListarUsuarios, Resultado<IReadOnlyList<UsuarioDto>>>
{
    public async Task<Resultado<IReadOnlyList<UsuarioDto>>> Handle(ListarUsuarios q, CancellationToken ct) =>
        Resultado.De(await usuarios.ListarAsync(ct));
}

/// <summary>Cria (Id nulo) ou altera um usuário. Na alteração, senha vazia mantém a atual.</summary>
public sealed record SalvarUsuario(long? Id, string Login, string? Senha, NivelAcesso Nivel, long? FuncionarioId, bool Ativo = true) : ICommand<long>
{
    public override string ToString() => $"SalvarUsuario {{ Id = {Id}, Login = {Login} }}";
}

public sealed class SalvarUsuarioValidator : AbstractValidator<SalvarUsuario>
{
    public SalvarUsuarioValidator()
    {
        RuleFor(c => c.Login).NotEmpty().Length(3, 50).Matches("^[a-zA-Z0-9._-]+$")
            .WithMessage("Use só letras, números, ponto, hífen e sublinhado no login.");
        RuleFor(c => c.Senha).NotEmpty().When(c => c.Id is null);
        RuleFor(c => c.Senha).Length(8, 200).When(c => !string.IsNullOrEmpty(c.Senha));
        RuleFor(c => c.Nivel).IsInEnum().NotEqual(NivelAcesso.ENTREGADOR).WithMessage("O acesso do entregador é criado em Entregas, Entregadores.");
    }
}

public sealed class SalvarUsuarioHandler(IUsuarioRepository usuarios, ISenhaServico senhas) : IRequestHandler<SalvarUsuario, Resultado<long>>
{
    public async Task<Resultado<long>> Handle(SalvarUsuario c, CancellationToken ct)
    {
        if (await usuarios.LoginEmUsoAsync(c.Login, c.Id, ct)) return Erro.Conflito("login_em_uso", "Este login já está em uso.");
        if (c.FuncionarioId is { } f && await usuarios.FuncionarioTemUsuarioAsync(f, c.Id, ct))
            return Erro.Conflito("funcionario_com_usuario", "Este funcionário já tem um usuário.");

        var hash = string.IsNullOrEmpty(c.Senha) ? null : senhas.Gerar(c.Senha);
        if (c.Id is not { } id) return await usuarios.InserirAsync(c.Login, hash!, c.Nivel, c.FuncionarioId, ct);

        if ((c.Nivel != NivelAcesso.ADMINISTRADOR || !c.Ativo) && await usuarios.ContarAdministradoresAsync(id, ct) == 0)
            return Erro.Regra("ultimo_administrador", "O sistema precisa de ao menos um administrador ativo.");
        return await usuarios.AtualizarAsync(id, c.Login, hash, c.Nivel, c.FuncionarioId, c.Ativo, ct) ? id : Erro.NaoEncontrado("Usuário");
    }
}
