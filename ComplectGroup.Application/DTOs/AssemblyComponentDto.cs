namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Строка состава сборки.
/// </summary>
public class AssemblyComponentDto
{
    public int Id { get; set; }

    public int AssemblyId { get; set; }

    public int Quantity { get; set; }

    /// <summary>
    /// Признак того, что строка описывает деталь
    /// </summary>
    public bool IsPart { get; set; }

    public int? PartId { get; set; }

    public string? PartName { get; set; }

    public string? PartChapterName { get; set; }

    public int? ComponentAssemblyId { get; set; }

    public string? ComponentAssemblyName { get; set; }

    /// <summary>
    /// Отображаемое наименование компонента
    /// </summary>
    public string ComponentName => IsPart
        ? PartName ?? string.Empty
        : ComponentAssemblyName ?? string.Empty;

    /// <summary>
    /// Отображаемый тип компонента
    /// </summary>
    public string ComponentTypeName => IsPart ? "Деталь" : "Сборка";
}
