using ComplectGroup.Domain.Entities.Planning;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Репозиторий журнала изменений дневной выработки.
/// </summary>
public interface IOperationProgressAuditRepository
{
    Task AddAsync(OperationProgressAudit audit, CancellationToken cancellationToken);

    Task<List<OperationProgressAudit>> GetByOperationIdAsync(
        int plannedOperationId,
        CancellationToken cancellationToken);

    Task<List<OperationProgressAudit>> GetByOperationIdsAsync(
        IReadOnlyCollection<int> plannedOperationIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// Журнал изменений выработки за период (по всем бригадам),
    /// с навигацией: операция → маршрут/тип, позиция → деталь, бригада.
    /// </summary>
    Task<List<OperationProgressAudit>> GetForPeriodAsync(
        DateTime from,
        DateTime to,
        string? userId,
        CancellationToken cancellationToken);
}
