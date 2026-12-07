namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Запись журнала изменений дневной выработки по операции.
/// Хранит старое и новое значение, кто и когда изменил.
/// </summary>
public class OperationProgressAudit
{
    public int Id { get; set; }

    public int PlannedOperationId { get; set; }

    public PlannedOperation PlannedOperation { get; set; } = null!;

    /// <summary>
    /// Идентификатор изменённой записи выработки (может быть удалена).
    /// </summary>
    public int? OperationProgressEntryId { get; set; }

    public ProgressAuditAction Action { get; set; }

    public DateTime EntryDate { get; set; }

    public int OldQuantity { get; set; }

    public int NewQuantity { get; set; }

    public decimal OldHours { get; set; }

    public decimal NewHours { get; set; }

    public string UserId { get; set; } = string.Empty;

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    public string? Reason { get; set; }
}
