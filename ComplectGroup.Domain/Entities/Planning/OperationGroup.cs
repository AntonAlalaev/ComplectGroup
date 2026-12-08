namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Группа операций (например: заготовительные, обработка, сборочные, отделочные)
/// </summary>
public class OperationGroup
{
    /// <summary>
    /// Идентификатор группы операций
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Название группы операций
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Описание группы операций
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Номер группы (передела) для сортировки колонок в балансировке.
    /// Пусто — группа идёт в начале, отсортированная по Id.
    /// </summary>
    public int? SortOrder { get; set; }

    /// <summary>
    /// Типы операций, входящие в группу
    /// </summary>
    public ICollection<OperationType> OperationTypes { get; set; } = new List<OperationType>();
}
