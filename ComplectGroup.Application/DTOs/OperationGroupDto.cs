namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Модель группы операций для передачи данных
/// </summary>
public class OperationGroupDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>
    /// Номер группы (передела) для сортировки колонок в балансировке.
    /// </summary>
    public int? SortOrder { get; set; }

    /// <summary>
    /// Количество типов операций в группе
    /// </summary>
    public int OperationTypesCount { get; set; }
}
