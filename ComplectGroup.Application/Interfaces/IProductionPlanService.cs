using ComplectGroup.Application.DTOs;
using ComplectGroup.Domain.Entities.Planning;

namespace ComplectGroup.Application.Interfaces;

using ComplectGroup.Application.DTOs;

/// <summary>
/// Сводка по закрытию плана: остатки выпуска и сдачи.
/// </summary>
public class PlanCloseSummaryDto
{
    public int ItemsTotal { get; set; }
    public int ItemsComplete { get; set; }
    public int ItemsIncomplete { get; set; }
    public int RemainingProduction { get; set; }
    public int RemainingHandover { get; set; }
}

public interface IProductionPlanService
{
    Task<List<ProductionPlanDto>> GetAllAsync(CancellationToken cancellationToken);

    Task<ProductionPlanDto> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task<ProductionPlanDto> CreateAsync(
        DateTime periodStart,
        DateTime periodEnd,
        string? notes,
        bool allowOverlap,
        CancellationToken cancellationToken);

    Task<ProductionPlanDto> AddItemAsync(
        int planId,
        int partId,
        int quantity,
        int? sourceRequirementId,
        CancellationToken cancellationToken,
        int? complectationId = null,
        DateOnly? shipmentDate = null,
        int priority = 2);

    Task<ProductionPlanDto> ReplaceItemsAsync(
        int planId,
        List<int> partIds,
        List<int> quantities,
        CancellationToken cancellationToken);

    Task RemoveItemAsync(int planId, int itemId, CancellationToken cancellationToken);

    Task ApproveAsync(int planId, CancellationToken cancellationToken);

    Task StartAsync(int planId, CancellationToken cancellationToken);

    /// <summary>
    /// Сводка по закрытому плану: что осталось невыполненным.
    /// allowIncomplete — закрыть план с остатками (осознанное решение);
    /// иначе закрытие блокируется при незавершённых операциях.
    /// </summary>
    Task<PlanCloseSummaryDto> CloseAsync(int planId, bool allowIncomplete, CancellationToken cancellationToken);

    /// <summary>
    /// Изменить приоритет позиции плана (1 — срочно, 2 — обычный, 3 — низкий).
    /// </summary>
    Task SetItemPriorityAsync(
        int planId,
        int itemId,
        int priority,
        CancellationToken cancellationToken);

    /// <summary>
    /// Создать новый план из недопроизведённых позиций исходного плана
    /// (перебалансировка остатка).
    /// </summary>
    Task<ProductionPlanDto> CreateRemainingPlanAsync(
        int sourcePlanId,
        DateTime periodStart,
        DateTime periodEnd,
        bool allowOverlap,
        string userId,
        CancellationToken cancellationToken);

    Task AddProgressAsync(
        int planId,
        int operationId,
        int quantity,
        decimal hours,
        DateTime? entryDate,
        string? notes,
        string userId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Изменить дневную выработку (с пересчётом промежуточных складов).
    /// </summary>
    Task UpdateProgressAsync(
        int planId,
        int operationId,
        int entryId,
        int quantity,
        decimal hours,
        DateTime? entryDate,
        string? notes,
        string? reason,
        string userId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Удалить дневную выработку (с пересчётом промежуточных складов).
    /// </summary>
    Task DeleteProgressAsync(
        int planId,
        int operationId,
        int entryId,
        string? reason,
        string userId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Сдать готовую продукцию финальной операции на склад готовой продукции.
    /// </summary>
    Task HandoverOperationToWarehouseAsync(
        int planId,
        int operationId,
        int quantity,
        string userId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Корректировка сдачи: вернуть готовую продукцию со склада ГП на склад бригады.
    /// </summary>
    Task ReturnFromFinishedGoodsAsync(
        int planId,
        int operationId,
        int quantity,
        string userId,
        string? notes,
        CancellationToken cancellationToken);

    Task SkipOperationAsync(
        int planId,
        int operationId,
        string reason,
        string userId,
        CancellationToken cancellationToken);

    Task<List<BrigadeWorkloadDto>> GetWorkloadByBrigadeAsync(
        DateTime periodStart,
        DateTime periodEnd,
        CancellationToken cancellationToken);
}
