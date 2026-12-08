namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Подробная информация о сборке с составом и входимостью.
/// </summary>
public class AssemblyDetailDto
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
    /// Состав сборки
    /// </summary>
    public List<AssemblyComponentDto> Components { get; set; } = new();

    /// <summary>
    /// Сборки, в которые входит текущая сборка
    /// </summary>
    public List<AssemblyUsageDto> UsedIn { get; set; } = new();
}
