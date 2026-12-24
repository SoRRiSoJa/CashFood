using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CashFood.Application.Seguranca;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CashFood.Infrastructure.Seguranca;

public sealed class JwtOpcoes
{
    public const string Secao = "Jwt";
    [Required, MinLength(32, ErrorMessage = "Jwt__Chave deve ter ao menos 32 caracteres.")] public string Chave { get; set; } = "";
    [Required] public string Emissor { get; set; } = "CashFood";
    [Required] public string Audiencia { get; set; } = "CashFood";
    [Range(5, 1440)] public int MinutosValidade { get; set; } = 600;

    public SymmetricSecurityKey ChaveAssinatura => new(Encoding.UTF8.GetBytes(Chave));
}

public sealed class TokenServico(IOptions<JwtOpcoes> opcoes, TimeProvider tempo) : ITokenServico
{
    public (string Token, DateTimeOffset ExpiraEm) Emitir(long usuarioId, string login, NivelAcesso nivel)
    {
        var o = opcoes.Value;
        var agora = tempo.GetUtcNow();
        var expiraEm = agora.AddMinutes(o.MinutosValidade);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = o.Emissor, Audience = o.Audiencia, IssuedAt = agora.UtcDateTime, NotBefore = agora.UtcDateTime, Expires = expiraEm.UtcDateTime,
            Subject = new ClaimsIdentity([new("sub", usuarioId.ToString()), new("name", login), new("role", nivel.ToString())]),
            SigningCredentials = new SigningCredentials(o.ChaveAssinatura, SecurityAlgorithms.HmacSha256)
        });
        return (token, expiraEm);
    }
}

/// <summary>PBKDF2-SHA256. O formato guarda as iterações, então o custo pode subir sem invalidar senhas antigas.</summary>
public sealed class SenhaServico : ISenhaServico
{
    private const int Iteracoes = 600_000;

    public string Gerar(string senha)
    {
        var sal = RandomNumberGenerator.GetBytes(16);
        return $"pbkdf2${Iteracoes}${Convert.ToBase64String(sal)}${Convert.ToBase64String(Derivar(senha, sal, Iteracoes))}";
    }

    public bool Conferir(string senha, string hash)
    {
        if (hash.Split('$') is not ["pbkdf2", var iteracoes, var sal, var esperado] || !int.TryParse(iteracoes, out var n)) return false;
        return CryptographicOperations.FixedTimeEquals(Derivar(senha, Convert.FromBase64String(sal), n), Convert.FromBase64String(esperado));
    }

    private static byte[] Derivar(string senha, byte[] sal, int iteracoes) => Rfc2898DeriveBytes.Pbkdf2(senha, sal, iteracoes, HashAlgorithmName.SHA256, 32);
}

public sealed class Relogio(TimeProvider tempo, IOptions<EstabelecimentoOpcoes> opcoes) : IRelogio
{
    private readonly TimeZoneInfo _fuso = TimeZoneInfo.FindSystemTimeZoneById(opcoes.Value.FusoHorario);
    public DateTimeOffset Agora => TimeZoneInfo.ConvertTime(tempo.GetUtcNow(), _fuso);
    public DateOnly Hoje => DateOnly.FromDateTime(Agora.DateTime);
}

public sealed class EstabelecimentoOpcoes
{
    public const string Secao = "Estabelecimento";
    [Required] public string FusoHorario { get; set; } = "America/Sao_Paulo";
}
