namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Выполняет блок операций в одной транзакции базы данных.
/// Вложенные вызовы выполняются в текущей транзакции без вложения.
/// </summary>
public interface IDbTransactionRunner
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken);

    /// <summary>Вариант для операций без результата.</summary>
    Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
}
