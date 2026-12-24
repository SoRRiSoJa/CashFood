namespace CashFood.Application.Comum;

/// <summary>Marca requisições que rodam dentro de uma transação.</summary>
public interface ITransacional;

public interface ICommand<T> : IRequest<Resultado<T>>, ITransacional;

public interface IQuery<T> : IRequest<Resultado<T>>;

/// <summary>Comando que não pode ter efeito duas vezes (duplo clique, retry de rede).</summary>
public interface IIdempotente
{
    Guid? ChaveIdempotencia { get; }
}

public sealed record Pagina<T>(IReadOnlyList<T> Itens, int Total, int Numero, int Tamanho)
{
    public int TotalPaginas => Tamanho == 0 ? 0 : (int)Math.Ceiling(Total / (double)Tamanho);
}

public sealed record Paginacao(int Numero = 1, int Tamanho = 50)
{
    public int Limite => Math.Clamp(Tamanho, 1, 200);
    public int Deslocamento => (Math.Max(Numero, 1) - 1) * Limite;
}
