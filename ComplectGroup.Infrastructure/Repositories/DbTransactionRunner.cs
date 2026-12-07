using ComplectGroup.Application.Interfaces;
using ComplectGroup.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Storage;

namespace ComplectGroup.Infrastructure.Repositories;

/// <summary>
/// Обёртка атомарных операций: группа SaveChanges выполняется в одной транзакции.
/// Вложенные вызовы выполняются в уже открытой транзакции.
/// </summary>
public class DbTransactionRunner : IDbTransactionRunner
{
    private readonly AppDbContext _context;

    public DbTransactionRunner(AppDbContext context)
    {
        _context = context;
    }

    public async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken)
    {
        // Уже внутри транзакции (вложенный вызов) — выполняем как есть.
        if (_context.Database.CurrentTransaction != null)
            return await action(cancellationToken);

        await using IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var result = await action(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task ExecuteAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync<object?>(
            async ct =>
            {
                await action(ct);
                return null;
            },
            cancellationToken);
    }
}
