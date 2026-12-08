namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Краткая информация о сборке для списка сборок.
/// </summary>
public class AssemblyDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>
    /// Шифр чертежа сборки
    /// </summary>
    public string? DrawingCode { get; set; }

    /// <summary>
    /// Покупное изделие (ПКИ)
    /// </summary>
    public bool IsPurchased { get; set; }

    /// <summary>
    /// Общее количество строк состава
    /// </summary>
    public int ComponentsCount { get; set; }

    /// <summary>
    /// Количество деталей в составе (строки состава)
    /// </summary>
    public int PartsCount { get; set; }

    /// <summary>
    /// Количество вложенных сборок в составе (строки состава)
    /// </summary>
    public int SubAssembliesCount { get; set; }
}
