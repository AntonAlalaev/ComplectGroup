namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Модель бригады для передачи данных
/// </summary>
public class BrigadeDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>
    /// Номер бригады для сортировки в формах и балансировке.
    /// </summary>
    public int? SortOrder { get; set; }

    public bool IsActive { get; set; }

    /// <summary>
    /// Численность бригады, человек
    /// </summary>
    public int Headcount { get; set; } = 1;

    /// <summary>
    /// Продолжительность смены, минут
    /// </summary>
    public int ShiftMinutes { get; set; } = 480;

    /// <summary>
    /// Количество смен в сутки
    /// </summary>
    public int ShiftsPerDay { get; set; } = 1;

    /// <summary>
    /// Количество рабочих дней в неделю
    /// </summary>
    public int WorkingDaysPerWeek { get; set; } = 5;

    /// <summary>
    /// Основной передел (группа операций)
    /// </summary>
    public int? OperationGroupId { get; set; }

    /// <summary>
    /// Название основного передела
    /// </summary>
    public string? OperationGroupName { get; set; }

    /// <summary>
    /// Количество операций, выполняемых бригадой
    /// </summary>
    public int OperationsCount { get; set; }

    /// <summary>
    /// Суммарная плановая трудоёмкость операций бригады
    /// </summary>
    public decimal TotalPlannedHours { get; set; }
}
