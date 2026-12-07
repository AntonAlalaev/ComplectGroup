using ComplectGroup.Domain.Entities;

namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Плановая операция в производственном плане
/// </summary>
public class PlannedOperation
{
    public int Id { get; set; }

    public int ProductionPlanItemId { get; set; }

    public ProductionPlanItem ProductionPlanItem { get; set; } = null!;

    /// <summary>
    /// Ссылка на операцию технологического маршрута (трудовую норму)
    /// </summary>
    public int PartOperationId { get; set; }

    public PartOperation PartOperation { get; set; } = null!;

    public int BrigadeId { get; set; }

    public Brigade Brigade { get; set; } = null!;

    /// <summary>
    /// Плановое количество деталей по операции, шт. (фиксируется при добавлении в план)
    /// </summary>
    public int PlannedQuantity { get; set; }

    /// <summary>
    /// Плановая трудоёмкость (Quantity × норма времени)
    /// </summary>
    public decimal PlannedHours { get; set; }

    /// <summary>
    /// Статус операции
    /// </summary>
    public PlannedOperationStatus Status { get; set; } = PlannedOperationStatus.Pending;

    /// <summary>
    /// Фактические трудозатраты (заполняются при отметке выполнения)
    /// </summary>
    public decimal? ActualHours { get; set; }

    /// <summary>
    /// Фактически изготовленное количество деталей, шт. (заполняется при отметке выполнения)
    /// </summary>
    public int? ActualQuantity { get; set; }

    /// <summary>
    /// Дата фактического завершения
    /// </summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>
    /// Причина пропуска (при статусе Skipped)
    /// </summary>
    public string? SkipReason { get; set; }

    /// <summary>
    /// Итерации выработки (день/смена)
    /// </summary>
    public ICollection<OperationProgressEntry> ProgressEntries { get; set; } = new List<OperationProgressEntry>();

    /// <summary>
    /// Добавить выработку по операции. Значения накапливаются нарастающим итогом.
    /// </summary>
    public void AddProgress(OperationProgressEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (Status == PlannedOperationStatus.Skipped)
            throw new InvalidOperationException("Нельзя добавить выработку по пропущенной операции");

        if (entry.Quantity < 0)
            throw new ArgumentException("Количество не может быть отрицательным", nameof(entry));

        if (entry.Hours < 0)
            throw new ArgumentException("Часы не могут быть отрицательными", nameof(entry));

        if (entry.Quantity == 0 && entry.Hours == 0)
            throw new ArgumentException("Укажите количество или часы", nameof(entry));

        ProgressEntries.Add(entry);

        ActualQuantity = (ActualQuantity ?? 0) + entry.Quantity;
        ActualHours = (ActualHours ?? 0) + entry.Hours;

        if (PlannedQuantity > 0 && ActualQuantity >= PlannedQuantity)
        {
            Status = PlannedOperationStatus.Completed;
            CompletedAt = DateTime.UtcNow;
        }
        else
        {
            Status = PlannedOperationStatus.InProgress;
        }
    }

    /// <summary>
    /// Перевести операцию в работу
    /// </summary>
    public void Start()
    {
        if (Status != PlannedOperationStatus.Pending)
            throw new InvalidOperationException("В работу можно перевести только ожидающую операцию");

        Status = PlannedOperationStatus.InProgress;
    }

    /// <summary>
    /// Пропустить операцию с указанием причины
    /// </summary>
    public void Skip(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Необходимо указать причину пропуска", nameof(reason));

        if (Status == PlannedOperationStatus.Completed)
            throw new InvalidOperationException("Нельзя пропустить выполненную операцию");

        if (ProgressEntries.Count > 0)
            throw new InvalidOperationException(
                "Нельзя пропустить операцию с внесённой выработкой — сначала удалите записи выработки");

        Status = PlannedOperationStatus.Skipped;
        SkipReason = reason.Trim();
    }
}
