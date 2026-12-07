namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Остаток полуфабрикатов на складе бригады.
/// </summary>
public class BrigadeStockDto
{
    public int PartId { get; set; }
    public string PartName { get; set; } = string.Empty;
    public string ChapterName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string Kind { get; set; } = string.Empty;
    public int KindCode { get; set; }
    public DateTime LastModifiedDate { get; set; }
}

/// <summary>
/// Запись дневной выработки по операции в карточке бригады.
/// </summary>
public class BrigadeProgressEntryDto
{
    public int Id { get; set; }
    public DateTime EntryDate { get; set; }
    public int Quantity { get; set; }
    public decimal Hours { get; set; }
    public string? Notes { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Перемещение полуфабрикатов в истории бригады.
/// </summary>
public class BrigadeTransferDto
{
    public int Id { get; set; }
    public DateTime TransferDate { get; set; }
    public int PartId { get; set; }
    public string PartName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string Kind { get; set; } = string.Empty;
    public int KindCode { get; set; }
    public string? FromWarehouseName { get; set; }
    public string? ToWarehouseName { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public bool IsReversed { get; set; }
}

/// <summary>
/// Запись журнала изменений дневной выработки.
/// </summary>
public class ProgressAuditDto
{
    public int Id { get; set; }
    public int? EntryId { get; set; }
    public string Action { get; set; } = string.Empty;
    public int ActionCode { get; set; }
    public DateTime EntryDate { get; set; }
    public int OldQuantity { get; set; }
    public int NewQuantity { get; set; }
    public decimal OldHours { get; set; }
    public decimal NewHours { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
    public string? Reason { get; set; }
}

/// <summary>
/// Операция бригады в плане производства.
/// </summary>
public class BrigadeOperationDto
{
    public int PlannedOperationId { get; set; }
    public int PlanId { get; set; }
    public int PlanItemId { get; set; }

    public int PartId { get; set; }
    public string PartName { get; set; } = string.Empty;
    public string ChapterName { get; set; } = string.Empty;
    public string? ComplectationNumber { get; set; }
    public DateOnly? ShipmentDate { get; set; }

    /// <summary>Приоритет позиции плана (1 — срочно, 2 — обычный, 3 — низкий).</summary>
    public int Priority { get; set; } = 2;

    public int OperationTypeId { get; set; }
    public string OperationTypeCode { get; set; } = string.Empty;
    public string OperationTypeName { get; set; } = string.Empty;
    public int SequenceNumber { get; set; }

    public int BrigadeId { get; set; }
    public string BrigadeName { get; set; } = string.Empty;

    public int PlannedQuantity { get; set; }
    public decimal PlannedHours { get; set; }
    public int ActualQuantity { get; set; }
    public decimal ActualHours { get; set; }
    public int RemainingQuantity { get; set; }

    /// <summary>
    /// Доступно полуфабрикатов на складе бригады для входа в операцию.
    /// </summary>
    public int AvailableInput { get; set; }

    /// <summary>
    /// Остаток детали на складе бригады (для сдачи готовой продукции).
    /// </summary>
    public int StockQuantity { get; set; }

    public bool IsFirstOperation { get; set; }
    public bool IsFinalOperation { get; set; }
    public string? NextBrigadeName { get; set; }

    /// <summary>
    /// Чисто сдано на склад ГП по операции (сдача минус возвраты).
    /// Доступно к возврату при корректировке сдачи.
    /// </summary>
    public int HandedOverQuantity { get; set; }

    public string Status { get; set; } = string.Empty;
    public int StatusCode { get; set; }

    public List<BrigadeProgressEntryDto> ProgressEntries { get; set; } = new();

    /// <summary>
    /// Журнал изменений дневной выработки по операции.
    /// </summary>
    public List<ProgressAuditDto> Audit { get; set; } = new();
}

/// <summary>
/// Карточка плана бригады.
/// </summary>
public class BrigadePlanDto
{
    public int BrigadeId { get; set; }
    public string BrigadeName { get; set; } = string.Empty;
    public string? OperationGroupName { get; set; }

    public int Headcount { get; set; } = 1;
    public int ShiftMinutes { get; set; } = 480;
    public int ShiftsPerDay { get; set; } = 1;
    public int WorkingDaysPerWeek { get; set; } = 5;

    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public int WorkingDays { get; set; }
    public decimal FundMinutes { get; set; }

    public decimal PlannedHours { get; set; }
    public decimal ActualHours { get; set; }
    public decimal PlanLoadPercent { get; set; }

    public List<BrigadeOperationDto> Operations { get; set; } = new();
    public List<BrigadeStockDto> Stock { get; set; } = new();
    public List<BrigadeTransferDto> Transfers { get; set; } = new();
}

/// <summary>
/// Строка списка бригад с загрузкой.
/// </summary>
public class BrigadeListItemDto
{
    public int BrigadeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? OperationGroupName { get; set; }
    public int Headcount { get; set; } = 1;

    public int OperationsCount { get; set; }
    public int CompletedCount { get; set; }
    public int InProgressCount { get; set; }
    public int PendingCount { get; set; }
    public int OverdueCount { get; set; }

    public decimal PlannedHours { get; set; }
    public decimal ActualHours { get; set; }
    public decimal FundHours { get; set; }
    public decimal LoadPercent { get; set; }

    public int StockPositions { get; set; }
    public int StockQuantity { get; set; }
}
