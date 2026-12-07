using ComplectGroup.Domain.Entities;

namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Журнал перемещений полуфабрикатов: выпуск на склад бригады,
/// передача следующему переделу и сдача на склад готовой продукции.
/// </summary>
public class BrigadeTransfer
{
    public int Id { get; set; }

    public DateTime TransferDate { get; set; } = DateTime.Today;

    public int PartId { get; set; }

    public Part Part { get; set; } = null!;

    public int Quantity { get; set; }

    public BrigadeTransferKind Kind { get; set; } = BrigadeTransferKind.ProductionOutput;

    /// <summary>
    /// Склад-источник. Null — выпуск из производства (первая операция).
    /// </summary>
    public int? FromBrigadeWarehouseId { get; set; }

    public BrigadeWarehouse? FromBrigadeWarehouse { get; set; }

    /// <summary>
    /// Склад-получатель. Null — склад готовой продукции.
    /// </summary>
    public int? ToBrigadeWarehouseId { get; set; }

    public BrigadeWarehouse? ToBrigadeWarehouse { get; set; }

    public int? ProductionPlanId { get; set; }

    public ProductionPlan? ProductionPlan { get; set; }

    public int? PlannedOperationId { get; set; }

    public PlannedOperation? PlannedOperation { get; set; }

    /// <summary>
    /// Запись выработки, породившая перемещение (для отмены/корректировки).
    /// </summary>
    public int? OperationProgressEntryId { get; set; }

    public OperationProgressEntry? OperationProgressEntry { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Перемещение отменено (запись выработки изменена или удалена).
    /// </summary>
    public bool IsReversed { get; set; }

    public DateTime? ReversedAt { get; set; }

    public string? ReversedBy { get; set; }
}
