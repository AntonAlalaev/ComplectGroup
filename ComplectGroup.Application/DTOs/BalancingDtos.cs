namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Фильтр формы балансировки производства.
/// </summary>
public class BalanceFilterDto
{
    /// <summary>Начало периода плана.</summary>
    public DateTime PlanPeriodStart { get; set; }

    /// <summary>Конец периода плана.</summary>
    public DateTime PlanPeriodEnd { get; set; }

    /// <summary>Начало диапазона дат отгрузки (включительно).</summary>
    public DateOnly? ShippingFrom { get; set; }

    /// <summary>Конец диапазона дат отгрузки (включительно).</summary>
    public DateOnly? ShippingTo { get; set; }

    /// <summary>Выбранные комплектации. Пусто — все подходящие.</summary>
    public List<int> ComplectationIds { get; set; } = new();

    /// <summary>Выбранные разделы. Пусто — все.</summary>
    public List<int> ChapterIds { get; set; } = new();

    /// <summary>Выбранные переделы для отображения колонок. Пусто — все.</summary>
    public List<int> OperationGroupIds { get; set; } = new();

    /// <summary>
    /// Режим колонок: false — по переделам (группы операций, как раньше),
    /// true — по бригадам: колонка на каждую бригаду-передел, трудоёмкость
    /// суммируется по всем операциям бригады, видны все бригады.
    /// </summary>
    public bool ByBrigade { get; set; }

    /// <summary>Оставлять только строки с дефицитом.</summary>
    public bool OnlyDeficit { get; set; }

    /// <summary>
    /// Скрыть покупные изделия (ПКИ): строки деталей с флагом ПКИ
    /// и деталей, входящих в сборки-ПКИ, исключаются из расчёта.
    /// </summary>
    public bool HidePurchased { get; set; }
}

/// <summary>
/// Опция фильтра (комплектация/раздел/передел).
/// </summary>
public class BalanceOptionDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// Опция комплектации в фильтре.
/// </summary>
public class BalanceComplectationOptionDto
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public DateOnly ShippingDate { get; set; }
    public string Customer { get; set; } = string.Empty;
}

/// <summary>
/// Норма по конкретной паре «передел + бригада».
/// </summary>
public class BalanceNormDto
{
    public int OperationGroupId { get; set; }
    public string OperationGroupName { get; set; } = string.Empty;
    public int BrigadeId { get; set; }
    public string BrigadeName { get; set; } = string.Empty;

    /// <summary>Нормо-часы на 1 изделие.</summary>
    public decimal NormHours { get; set; }
}

/// <summary>
/// Колонка таблицы: передел + бригада.
/// </summary>
public class BalanceColumnDto
{
    public int OperationGroupId { get; set; }
    public string OperationGroupName { get; set; } = string.Empty;
    public int BrigadeId { get; set; }
    public string BrigadeName { get; set; } = string.Empty;

    public int Headcount { get; set; } = 1;
    public int ShiftMinutes { get; set; } = 480;
    public int ShiftsPerDay { get; set; } = 1;
    public int WorkingDaysPerWeek { get; set; } = 5;

    /// <summary>Доступный фонд времени бригады за период плана, минут.</summary>
    public decimal FundMinutes { get; set; }

    public string Key => $"{OperationGroupId}:{BrigadeId}";
}

/// <summary>
/// Группа колонок по переделу.
/// </summary>
public class BalanceGroupDto
{
    public int OperationGroupId { get; set; }
    public string OperationGroupName { get; set; } = string.Empty;
    public List<BalanceColumnDto> Columns { get; set; } = new();
    public decimal FundMinutes { get; set; }
}

/// <summary>
/// Строка таблицы: комплектация + деталь.
/// </summary>
public class BalanceRowDto
{
    public int ComplectationId { get; set; }
    public string ComplectationNumber { get; set; } = string.Empty;
    public DateOnly ShippingDate { get; set; }

    public int PartId { get; set; }
    public string PartName { get; set; } = string.Empty;
    public int ChapterId { get; set; }
    public string ChapterName { get; set; } = string.Empty;

    /// <summary>Сборочная единица (ближайшие родительские сборки).</summary>
    public string? AssemblyName { get; set; }

    /// <summary>Путь вложенности сборок для подсказки.</summary>
    public string? AssemblyPath { get; set; }

    /// <summary>Позиции комплектации, из которых собрана строка.</summary>
    public List<int> SourcePositionIds { get; set; } = new();

    /// <summary>Сколько осталось отгрузить по данной комплектации.</summary>
    public int RemainingQuantity { get; set; }

    /// <summary>Сколько уже отгружено клиенту по этой строке.</summary>
    public int ShippedQuantity { get; set; }

    /// <summary>Суммарная потребность по детали по всем выбранным комплектациям.</summary>
    public int TotalDemand { get; set; }

    /// <summary>Остаток на складе.</summary>
    public int WarehouseQuantity { get; set; }

    /// <summary>Общий дефицит по детали: max(0, TotalDemand - WarehouseQuantity).</summary>
    public int TotalDeficit { get; set; }

    /// <summary>Дефицит, отнесённый на эту строку с учётом порядка отгрузки.</summary>
    public int RowDeficit { get; set; }

    /// <summary>Уже запланировано в других активных планах (по комплектации + детали).</summary>
    public int AlreadyPlannedQuantity { get; set; }

    /// <summary>Суммарные нормо-часы на 1 изделие.</summary>
    public decimal TotalNormHours { get; set; }

    /// <summary>Нормо-часы по колонкам, ключ — «groupId:brigadeId».</summary>
    public Dictionary<string, decimal> NormHoursByColumn { get; set; } = new();

    /// <summary>Развёрнутый список норм (для подсказок).</summary>
    public List<BalanceNormDto> Norms { get; set; } = new();
}

/// <summary>
/// Результат расчёта формы балансировки.
/// </summary>
public class BalanceResultDto
{
    public DateTime PlanPeriodStart { get; set; }
    public DateTime PlanPeriodEnd { get; set; }

    public List<BalanceRowDto> Rows { get; set; } = new();
    public List<BalanceGroupDto> Groups { get; set; } = new();

    public List<BalanceComplectationOptionDto> Complectations { get; set; } = new();
    public List<BalanceOptionDto> Chapters { get; set; } = new();
    public List<BalanceOptionDto> OperationGroups { get; set; } = new();

    /// <summary>Суммарный фонд времени по всем колонкам (без учёта дублей).</summary>
    public decimal TotalFundMinutes { get; set; }

    /// <summary>Количество рабочих дней в периоде плана (для подсказки).</summary>
    public int WorkingDays { get; set; }

    /// <summary>Есть ли пересечение периода с активными планами.</summary>
    public bool HasOverlappingPlan { get; set; }
}

/// <summary>
/// Запрос на создание производственного плана из формы балансировки.
/// </summary>
public class BalanceSaveRequest
{
    public DateTime PlanPeriodStart { get; set; }
    public DateTime PlanPeriodEnd { get; set; }
    public string? Notes { get; set; }
    public bool AllowOverlap { get; set; }

    public List<BalanceSaveRowDto> Rows { get; set; } = new();
}

/// <summary>
/// Строка для сохранения в план.
/// </summary>
public class BalanceSaveRowDto
{
    public int ComplectationId { get; set; }
    public int PartId { get; set; }
    public int Quantity { get; set; }
    public int? SourcePositionId { get; set; }
    public DateOnly? ShipmentDate { get; set; }
}
