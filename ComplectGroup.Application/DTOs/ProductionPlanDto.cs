using ComplectGroup.Domain.Entities;

namespace ComplectGroup.Application.DTOs;

public class OperationProgressEntryDto
{
    public int Id { get; set; }
    public DateTime EntryDate { get; set; }
    public int Quantity { get; set; }
    public decimal Hours { get; set; }
    public string? Notes { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class PlannedOperationDto
{
    public int Id { get; set; }
    public int ProductionPlanItemId { get; set; }
    public int PartOperationId { get; set; }
    public string OperationTypeCode { get; set; } = string.Empty;
    public string OperationTypeName { get; set; } = string.Empty;
    public int BrigadeId { get; set; }
    public string BrigadeName { get; set; } = string.Empty;
    public int PlannedQuantity { get; set; }
    public decimal PlannedHours { get; set; }
    public string Status { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public decimal? ActualHours { get; set; }
    public int? ActualQuantity { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? SkipReason { get; set; }
    public List<OperationProgressEntryDto> ProgressEntries { get; set; } = new();
}

public class ProductionPlanItemDto
{
    public int Id { get; set; }
    public int PartId { get; set; }
    public string PartName { get; set; } = string.Empty;
    public string ChapterName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int? SourceRequirementId { get; set; }

    /// <summary>Комплектация, из которой пришла позиция (null для ручного плана).</summary>
    public int? ComplectationId { get; set; }

    /// <summary>Номер комплектации.</summary>
    public string? ComplectationNumber { get; set; }

    /// <summary>Дата отгрузки на момент планирования.</summary>
    public DateOnly? ShipmentDate { get; set; }

    /// <summary>Приоритет изготовления: 1 — срочно, 2 — обычный, 3 — низкий.</summary>
    public int Priority { get; set; } = 2;
    public List<PlannedOperationDto> PlannedOperations { get; set; } = new();
    public decimal TotalPlannedHours { get; set; }

    /// <summary>
    /// Изготовлено деталей (минимум по операциям), шт.
    /// </summary>
    public int ProducedQuantity { get; set; }

    /// <summary>
    /// Сдано на склад по этому плану, шт.
    /// </summary>
    public int HandedOverQuantity { get; set; }

    /// <summary>
    /// Осталось сдать на склад, шт.
    /// </summary>
    public int RemainingToHandover => Math.Max(0, Quantity - HandedOverQuantity);
}

public class ProductionPlanDto
{
    public int Id { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public string Status { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string Kind { get; set; } = string.Empty;
    public int KindCode { get; set; }
    public string? Notes { get; set; }
    public List<ProductionPlanItemDto> Items { get; set; } = new();
    public decimal TotalPlannedHours { get; set; }
    public int TotalOperations { get; set; }
    public int CompletedOperations { get; set; }
}

public class BrigadeWorkloadDto
{
    public int BrigadeId { get; set; }
    public string BrigadeName { get; set; } = string.Empty;
    public decimal TotalPlannedHours { get; set; }
    public decimal TotalActualHours { get; set; }
    public int OperationsCount { get; set; }
    public int CompletedCount { get; set; }
}
