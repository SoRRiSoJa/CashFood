using CashFood.Application.Seguranca;

namespace CashFood.Infrastructure.Repositorios;

public sealed class UsuarioRepository(SessaoDb db) : IUsuarioRepository
{
    public Task<UsuarioCredencial?> BuscarPorLoginAsync(string login, CancellationToken ct) =>
        db.ObterAsync<UsuarioCredencial>("select id, login, senha_hash, nivel, ativo from usuario where lower(login) = lower(@login)", new { login }, ct);

    public Task<IReadOnlyList<UsuarioDto>> ListarAsync(CancellationToken ct) => db.ListarAsync<UsuarioDto>("""
        select u.id, u.login, u.nivel, u.ativo, u.funcionario_id, p.nome as funcionario
          from usuario u left join pessoa p on p.id = u.funcionario_id where u.nivel <> 'ENTREGADOR' order by u.login
        """, null, ct);

    public Task<bool> LoginEmUsoAsync(string login, long? excetoId, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from usuario where lower(login) = lower(@login) and id is distinct from @excetoId)", new { login, excetoId }, ct);

    public Task<bool> FuncionarioTemUsuarioAsync(long funcionarioId, long? excetoId, CancellationToken ct) => db.ValorAsync<bool>(
        "select exists (select 1 from usuario where funcionario_id = @funcionarioId and id is distinct from @excetoId)", new { funcionarioId, excetoId }, ct);

    public Task<int> ContarAdministradoresAsync(long? excetoId, CancellationToken ct) => db.ValorAsync<int>(
        "select count(*)::int from usuario where nivel = 'ADMINISTRADOR' and ativo and id is distinct from @excetoId", new { excetoId }, ct);

    public Task<long> InserirAsync(string login, string senhaHash, NivelAcesso nivel, long? funcionarioId, CancellationToken ct) => db.ValorAsync<long>(
        "insert into usuario (login, senha_hash, nivel, funcionario_id) values (@login, @senhaHash, @nivel, @funcionarioId) returning id",
        new { login, senhaHash, nivel = nivel.ToString(), funcionarioId }, ct);

    public async Task<bool> AtualizarAsync(long id, string login, string? senhaHash, NivelAcesso nivel, long? funcionarioId, bool ativo, CancellationToken ct) =>
        await db.ExecutarAsync("""
            update usuario set login = @login, senha_hash = coalesce(@senhaHash, senha_hash), nivel = @nivel, funcionario_id = @funcionarioId, ativo = @ativo
             where id = @id and nivel <> 'ENTREGADOR'
            """, new { id, login, senhaHash, nivel = nivel.ToString(), funcionarioId, ativo }, ct) == 1;
}
