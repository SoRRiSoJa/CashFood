using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CashFood.Application.Seguranca;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CashFood.Infrastructure.Persistencia;

public sealed class SeedOpcoes
{
    public const string Secao = "Seed";
    public string AdminLogin { get; set; } = "admin";
    /// <summary>Senha do primeiro administrador. Só é usada quando ainda não há usuários.</summary>
    public string? AdminSenha { get; set; }
    /// <summary>Carrega produtos, fichas e estoque de exemplo.</summary>
    public bool Demo { get; set; }
}

/// <summary>Aplica os scripts embarcados de Sql/ em ordem, uma vez cada, e cria o administrador inicial.</summary>
public sealed class Migrador(NpgsqlDataSource fonte, ISenhaServico senhas, IOptions<SeedOpcoes> opcoes, ILogger<Migrador> log)
{
    private const long ChaveTrava = 7_203_110_451;

    public async Task ExecutarAsync(CancellationToken ct = default)
    {
        await using var conexao = await fonte.OpenConnectionAsync(ct);
        // Serializa instâncias da API que sobem ao mesmo tempo.
        await conexao.ExecuteAsync("select pg_advisory_lock(@ChaveTrava)", new { ChaveTrava });
        try
        {
            await conexao.ExecuteAsync("""
                create table if not exists schema_migration (
                    nome text primary key, hash text not null, aplicado_em timestamptz not null default now())
                """);
            var aplicados = (await conexao.QueryAsync<(string Nome, string Hash)>("select nome, hash from schema_migration")).ToDictionary(x => x.Nome, x => x.Hash);

            await AplicarAsync(conexao, "Sql/migrations/", aplicados, ct);
            await AplicarAsync(conexao, "Sql/seeds/00", aplicados, ct);
            await CriarAdministradorAsync(conexao);
            if (opcoes.Value.Demo) await AplicarAsync(conexao, "Sql/seeds/demo/", aplicados, ct);
        }
        finally
        {
            await conexao.ExecuteAsync("select pg_advisory_unlock(@ChaveTrava)", new { ChaveTrava });
        }
    }

    private async Task AplicarAsync(NpgsqlConnection conexao, string prefixo, Dictionary<string, string> aplicados, CancellationToken ct)
    {
        var assembly = Assembly.GetExecutingAssembly();
        foreach (var nome in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefixo, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var leitor = new StreamReader(assembly.GetManifestResourceStream(nome)!);
            var sql = await leitor.ReadToEndAsync(ct);
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sql.ReplaceLineEndings("\n"))));
            if (aplicados.TryGetValue(nome, out var anterior))
            {
                if (anterior != hash) throw new InvalidOperationException($"O script {nome} mudou depois de aplicado. Crie uma nova migration.");
                continue;
            }
            await using var transacao = await conexao.BeginTransactionAsync(ct);
            await using (var comando = new NpgsqlCommand(sql, conexao, transacao)) await comando.ExecuteNonQueryAsync(ct);
            await conexao.ExecuteAsync("insert into schema_migration (nome, hash) values (@nome, @hash)", new { nome, hash }, transacao);
            await transacao.CommitAsync(ct);
            log.LogInformation("Script {Script} aplicado", nome);
        }
    }

    private async Task CriarAdministradorAsync(NpgsqlConnection conexao)
    {
        if (await conexao.ExecuteScalarAsync<bool>("select exists (select 1 from usuario)")) return;
        var seed = opcoes.Value;
        if (seed.AdminSenha is not { Length: >= 8 })
            throw new InvalidOperationException("Defina Seed__AdminSenha (mínimo de 8 caracteres) para criar o administrador inicial.");
        await conexao.ExecuteAsync("insert into usuario (login, senha_hash, nivel) values (@AdminLogin, @hash, 'ADMINISTRADOR')",
            new { seed.AdminLogin, hash = senhas.Gerar(seed.AdminSenha) });
        log.LogInformation("Administrador inicial {Login} criado", seed.AdminLogin);
    }
}
