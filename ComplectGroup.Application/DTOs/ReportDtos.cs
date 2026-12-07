namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Строка дашборда по производственному плану.
/// </summary>
public class DashboardPlanRowDto
{
    public int PlanId { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public string Status { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string Kind { get; set; } = string.Empty;

    public int ItemsTotal { get; set; }
    public int ItemsOverdue { get; set; }

    public int QuantityTotal { get; set; }
    public int ProducedTotal { get; set; }
    public int HandedOverTotal { get; set; }

    public decimal ProducedPercent => QuantityTotal > 0 ? ProducedTotal * 100m / QuantityTotal : 0;
    public decimal HandedOverPercent => QuantityTotal > 0 ? HandedOverTotal * 100m / QuantityTotal : 0;

    public int RemainingProduction => Math.Max(0, QuantityTotal - ProducedTotal);
    public int RemainingHandover => Math.Max(0, QuantityTotal - HandedOverTotal);
}

/// <summary>
/// Сводные показатели дашборда.
/// </summary>
public class DashboardSummaryDto
{
    public int ActivePlans { get; set; }
    public int OverdueItems { get; set; }
    public int RemainingProduction { get; set; }
    public int RemainingHandover { get; set; }
    public int OverloadedBrigades { get; set; }
    public int BrigadesWithWork { get; set; }
}

/// <summary>
/// Полный дашборд «План / Факт».
/// </summary>
public class DashboardDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public DashboardSummaryDto Summary { get; set; } = new();
    public List<DashboardPlanRowDto> Plans { get; set; } = new();
    public List<BrigadeListItemDto> Brigades { get; set; } = new();
}

/// <summary>
/// Строка журнала изменений выработки.
/// </summary>
public class ProgressJournalRowDto
{
    public DateTime ChangedAt { get; set; }
    public string Action { get; set; } = string.Empty;
    public int ActionCode { get; set; }
    public int PlanId { get; set; }
    public string BrigadeName { get; set; } = string.Empty;
    public string PartName { get; set; } = string.Empty;
    public string OperationCode { get; set; } = string.Empty;
    public string OperationTypeName { get; set; } = string.Empty;
    public DateTime EntryDate { get; set; }
    public int OldQuantity { get; set; }
    public int NewQuantity { get; set; }
    public decimal OldHours { get; set; }
    public decimal NewHours { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string? Reason { get; set; }
}

/// <summary>
/// Запрос журнала изменений выработки.
/// </summary>
public class ProgressJournalDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public string? UserId { get; set; }
    public List<ProgressJournalRowDto> Rows { get; set; } = new();
    public List<string> Users { get; set; } = new();
}
