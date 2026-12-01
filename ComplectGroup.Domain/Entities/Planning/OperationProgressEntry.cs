namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Запись о выработке по плановой операции — одна итерация (день/смена).
/// Позволяет вносить фактическое количество и часы нарастающим итогом.
/// </summary>
public class OperationProgressEntry
{
    public int Id { get; set; }

    public int PlannedOperationId { get; set; }

    public PlannedOperation PlannedOperation { get; set; } = null!;

    /// <summary>
    /// Дата, за которую внесена выработка (день/смена)
    /// </summary>
    public DateTime EntryDate { get; set; } = DateTime.Today;

    /// <summary>
    /// Изготовлено деталей за эту итерацию, шт.
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// Затрачено часов за эту итерацию.
    /// </summary>
    public decimal Hours { get; set; }

    /// <summary>
    /// Примечание (смена, комментарий мастера и т.п.)
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// ID пользователя, внёсшего выработку
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// Момент создания записи (UTC)
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
