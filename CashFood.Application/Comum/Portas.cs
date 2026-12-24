namespace CashFood.Application.Comum;

public interface IUnidadeDeTrabalho
{
    Task IniciarAsync(CancellationToken ct);
    Task ConfirmarAsync(CancellationToken ct);
    Task DesfazerAsync();
}

public interface IUsuarioAtual
{
    long Id { get; }
    NivelAcesso Nivel { get; }
}

/// <summary>Data e hora no fuso do estabelecimento.</summary>
public interface IRelogio
{
    DateTimeOffset Agora { get; }
    DateOnly Hoje { get; }
}

public interface IIdempotencia
{
    /// <summary>Falso quando a chave já foi usada.</summary>
    Task<bool> RegistrarAsync(Guid chave, string operacao, CancellationToken ct);
}

/// <summary>Grava o evento na mesma transação do comando; a entrega ocorre depois, com retry.</summary>
public interface IOutbox
{
    Task PublicarAsync<T>(T evento, CancellationToken ct) where T : IEvento;
}

/// <summary>Evento assíncrono. O consumidor é um handler do MediatR que recebe a transação do inbox.</summary>
public interface IEvento : INotification;
