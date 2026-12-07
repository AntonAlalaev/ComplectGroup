using ComplectGroup.Domain.Entities.Planning;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Репозиторий для работы с группами операций
/// </summary>
public interface IOperationGroupRepository
{
    Task<List<OperationGroup>> GetAllAsync(CancellationToken cancellationToken);

    Task<OperationGroup?> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task AddAsync(OperationGroup operationGroup, CancellationToken cancellationToken);

    Task UpdateAsync(OperationGroup operationGroup, CancellationToken cancellationToken);

    Task DeleteAsync(OperationGroup operationGroup, CancellationToken cancellationToken);

    Task<bool> ExistsByNameAsync(string name, int? excludeId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);
}
