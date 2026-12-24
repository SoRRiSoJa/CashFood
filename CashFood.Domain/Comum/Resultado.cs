namespace CashFood.Domain.Comum;

public enum TipoErro { Validacao, NaoEncontrado, Conflito, Regra, NaoAutorizado }

public sealed record Erro(string Codigo, string Mensagem, TipoErro Tipo, IReadOnlyDictionary<string, string[]>? Campos = null)
{
    public static Erro Regra(string codigo, string mensagem) => new(codigo, mensagem, TipoErro.Regra);
    public static Erro Conflito(string codigo, string mensagem) => new(codigo, mensagem, TipoErro.Conflito);
    public static Erro NaoEncontrado(string oQue) => new("nao_encontrado", $"{oQue}: registro não encontrado.", TipoErro.NaoEncontrado);
    public static Erro Validacao(IReadOnlyDictionary<string, string[]> campos) =>
        new("validacao", string.Join(" ", campos.Values.SelectMany(m => m).Distinct()), TipoErro.Validacao, campos);
}

/// <summary>Permite que behaviors genéricos criem uma falha sem reflexão.</summary>
public interface IResultado<out TSelf> where TSelf : IResultado<TSelf>
{
    bool Sucesso { get; }
    static abstract TSelf Falhar(Erro erro);
}

/// <summary>Sucesso com valor ou falha explícita. Falha de negócio esperada não é exceção.</summary>
public sealed class Resultado<T> : IResultado<Resultado<T>>
{
    private readonly T? _valor;

    private Resultado(T? valor, Erro? erro) => (_valor, Erro) = (valor, erro);

    public Erro? Erro { get; }
    public bool Sucesso => Erro is null;
    public T Valor => Sucesso ? _valor! : throw new InvalidOperationException($"Resultado em falha: {Erro!.Mensagem}");

    public static Resultado<T> Falhar(Erro erro) => new(default, erro);
    internal static Resultado<T> Criar(T valor) => new(valor, null);

    public static implicit operator Resultado<T>(T valor) => new(valor, null);
    public static implicit operator Resultado<T>(Erro erro) => new(default, erro);
}

/// <summary>Retorno de operações sem valor.</summary>
public readonly record struct Nada
{
    public static readonly Nada Valor = new();
}

/// <summary>Cria sucesso quando T é interface (C# não permite conversão implícita a partir de interface).</summary>
public static class Resultado
{
    public static Resultado<T> De<T>(T valor) => Resultado<T>.Criar(valor);
}
