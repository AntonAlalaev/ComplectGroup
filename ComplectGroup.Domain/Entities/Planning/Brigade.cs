namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Производственная бригада
/// </summary>
public class Brigade
{
    /// <summary>
    /// Идентификатор бригады
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Название бригады
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Описание бригады
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Номер бригады для сортировки в формах и балансировке.
    /// Пусто — бригада идёт в начале, отсортированная по Id.
    /// </summary>
    public int? SortOrder { get; set; }

    /// <summary>
    /// Признак активности бригады
    /// </summary>
    public bool IsActive { get; set; } = true;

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
    /// Количество рабочих дней в неделю (5, 6 или 7)
    /// </summary>
    public int WorkingDaysPerWeek { get; set; } = 5;

    /// <summary>
    /// Основной передел (группа операций) бригады
    /// </summary>
    public int? OperationGroupId { get; set; }

    /// <summary>
    /// Основной передел (группа операций) бригады
    /// </summary>
    public OperationGroup? OperationGroup { get; set; }

    /// <summary>
    /// Операции, выполняемые бригадой
    /// </summary>
    public ICollection<PartOperation> Operations { get; set; } = new List<PartOperation>();

    /// <summary>
    /// Промежуточный склад бригады (полуфабрикаты между переделами)
    /// </summary>
    public BrigadeWarehouse? Warehouse { get; set; }
}
