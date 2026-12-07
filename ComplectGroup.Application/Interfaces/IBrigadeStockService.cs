using ComplectGroup.Application.DTOs;
using ComplectGroup.Domain.Entities.Planning;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Движение полуфабрикатов по промежуточным складам бригад.
/// </summary>
public interface IBrigadeStockService
{
    /// <summary>
    /// Сколько деталей доступно на складе бригады.
    /// </summary>
    Task<int> GetAvailableAsync(int brigadeId, int partId, CancellationToken cancellationToken);

    /// <summary>
    /// Остатки склада бригады (только положительные).
    /// </summary>
    Task<List<BrigadeStockDto>> GetStockAsync(int brigadeId, CancellationToken cancellationToken);

    /// <summary>
    /// Проверить, что на складе бригады достаточно полуфабрикатов для операции.
    /// </summary>
    Task EnsureCanProduceAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        CancellationToken cancellationToken);

    /// <summary>
    /// Зафиксировать выпуск по операции и переместить полуфабрикаты
    /// на склад следующей бригады (или на склад своей бригады для финальной операции).
    /// </summary>
    Task RecordOutputAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        OperationProgressEntry entry,
        string userId,
        string? notes,
        CancellationToken cancellationToken);

    /// <summary>
    /// Отменить перемещение, связанное с записью выработки (для изменения/удаления).
    /// </summary>
    Task ReverseOutputForEntryAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        OperationProgressEntry entry,
        string userId,
        string? reason,
        CancellationToken cancellationToken);

    /// <summary>
    /// Сдать готовую продукцию финальной операции на склад готовой продукции.
    /// </summary>
    Task HandoverToFinishedGoodsAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        string userId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Корректировка сдачи: вернуть готовую продукцию со склада ГП
    /// на склад бригады (уменьшает сданное, позволяет править выработку).
    /// </summary>
    Task ReturnFromFinishedGoodsAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        string userId,
        string? notes,
        CancellationToken cancellationToken);

    /// <summary>
    /// Пропуск операции: передать ждущие входа полуфабрикаты
    /// со склада пропускающей бригады на склад следующей операции.
    /// </summary>
    Task RebalanceAfterSkipAsync(
        PlannedOperation skippedOperation,
        int? nextBrigadeId,
        string userId,
        string? reason,
        CancellationToken cancellationToken);
}
