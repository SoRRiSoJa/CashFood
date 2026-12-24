using System.Data;
using Npgsql;

namespace CashFood.Infrastructure.Persistencia;

/// <summary>Conexão e transação do escopo (requisição ou mensagem). Os repositórios só falam com o banco por aqui.</summary>
public sealed class SessaoDb(NpgsqlDataSource fonte) : IUnidadeDeTrabalho, IAsyncDisposable
{
    private NpgsqlConnection? _conexao;
    private NpgsqlTransaction? _transacao;

    private async Task<NpgsqlConnection> ConexaoAsync(CancellationToken ct) => _conexao ??= await fonte.OpenConnectionAsync(ct);

    public async Task IniciarAsync(CancellationToken ct)
    {
        if (_transacao is not null) throw new InvalidOperationException("Já existe uma transação aberta neste escopo.");
        _transacao = await (await ConexaoAsync(ct)).BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
    }

    public async Task ConfirmarAsync(CancellationToken ct)
    {
        await _transacao!.CommitAsync(ct);
        await _transacao.DisposeAsync();
        _transacao = null;
    }

    public async Task DesfazerAsync()
    {
        if (_transacao is null) return;
        await _transacao.DisposeAsync(); // o dispose desfaz o que não foi confirmado
        _transacao = null;
    }

    public async Task<IReadOnlyList<T>> ListarAsync<T>(string sql, object? p, CancellationToken ct) =>
        (await (await ConexaoAsync(ct)).QueryAsync<T>(Comando(sql, p, ct))).AsList();

    public async Task<T?> ObterAsync<T>(string sql, object? p, CancellationToken ct) =>
        await (await ConexaoAsync(ct)).QueryFirstOrDefaultAsync<T>(Comando(sql, p, ct));

    public async Task<int> ExecutarAsync(string sql, object? p, CancellationToken ct) =>
        await (await ConexaoAsync(ct)).ExecuteAsync(Comando(sql, p, ct));

    public async Task<T> ValorAsync<T>(string sql, object? p, CancellationToken ct) =>
        (await (await ConexaoAsync(ct)).ExecuteScalarAsync<T>(Comando(sql, p, ct)))!;

    /// <summary>Duas leituras: total e página. O filtro é o mesmo nas duas.</summary>
    public async Task<Pagina<T>> PaginarAsync<T>(string colunas, string origem, string ordem, DynamicParameters p, Paginacao pagina, CancellationToken ct)
    {
        p.Add("limite", pagina.Limite);
        p.Add("deslocamento", pagina.Deslocamento);
        var total = await ValorAsync<int>($"select count(*)::int {origem}", p, ct);
        var itens = await ListarAsync<T>($"select {colunas} {origem} order by {ordem} limit @limite offset @deslocamento", p, ct);
        return new Pagina<T>(itens, total, Math.Max(pagina.Numero, 1), pagina.Limite);
    }

    private CommandDefinition Comando(string sql, object? p, CancellationToken ct) => new(sql, p, _transacao, cancellationToken: ct);

    public async ValueTask DisposeAsync()
    {
        if (_transacao is not null) await _transacao.DisposeAsync();
        if (_conexao is not null) await _conexao.DisposeAsync();
    }
}

public static class Sql
{
    /// <summary>Padrão LIKE "contém" com os curingas do usuário escapados. Nulo quando não há busca.</summary>
    public static string? Contem(string? busca) => string.IsNullOrWhiteSpace(busca)
        ? null
        : $"%{busca.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";

    public static string? Nulo(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

internal sealed class DateOnlyHandler : SqlMapper.TypeHandler<DateOnly>
{
    public override void SetValue(IDbDataParameter parameter, DateOnly value)
    {
        parameter.DbType = DbType.Date;
        parameter.Value = value;
    }

    public override DateOnly Parse(object value) => value is DateOnly d ? d : DateOnly.FromDateTime((DateTime)value);
}

internal static class ConfiguracaoDapper
{
    internal static void Iniciar()
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        SqlMapper.AddTypeHandler(new DateOnlyHandler());
    }
}
