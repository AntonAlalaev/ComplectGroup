using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ComplectGroup.Infrastructure.Repositories;

/// <summary>
/// Репозиторий для работы с группами операций
/// </summary>
public class OperationGroupRepository : IOperationGroupRepository
{
    private readonly AppDbContext _context;

    public OperationGroupRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<OperationGroup>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _context.OperationGroups
            .AsNoTracking()
            .Include(g => g.OperationTypes)
            .OrderBy(g => g.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<OperationGroup?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.OperationGroups
            .AsNoTracking()
            .Include(g => g.OperationTypes)
            .FirstOrDefaultAsync(g => g.Id == id, cancellationToken);
    }

    public async Task AddAsync(OperationGroup operationGroup, CancellationToken cancellationToken)
    {
        await _context.OperationGroups.AddAsync(operationGroup, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(OperationGroup operationGroup, CancellationToken cancellationToken)
    {
        // Подключаем граф, но обновляем только саму группу, не затрагивая типы операций
        _context.Attach(operationGroup);
        foreach (var operationType in operationGroup.OperationTypes)
            _context.Entry(operationType).State = EntityState.Unchanged;

        _context.Entry(operationGroup).State = EntityState.Modified;

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(OperationGroup operationGroup, CancellationToken cancellationToken)
    {
        // Открепляем отслеживаемый экземпляр группы, чтобы не было конфликта ключей
        foreach (var entry in _context.ChangeTracker.Entries<OperationGroup>()
                     .Where(e => e.Entity.Id == operationGroup.Id)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }

        // Удаляем на уровне БД: внешний ключ OperationTypes настроен на ON DELETE SET NULL,
        // поэтому типы операций остаются, но без группы.
        await _context.OperationGroups
            .Where(g => g.Id == operationGroup.Id)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(string name, int? excludeId, CancellationToken cancellationToken)
    {
        // Сравниваем без учёта регистра на стороне приложения:
        // SQLite lower()/NOCASE не работают с кириллицей.
        var names = await _context.OperationGroups
            .Where(g => !excludeId.HasValue || g.Id != excludeId.Value)
            .Select(g => g.Name)
            .ToListAsync(cancellationToken);

        var normalized = name.Trim();
        return names.Any(n => string.Equals(n, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.OperationGroups.AnyAsync(g => g.Id == id, cancellationToken);
    }
}
