namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Информация о том, в какую сборку входит текущая сборка.
/// </summary>
public class AssemblyUsageDto
{
    public int AssemblyId { get; set; }

    public string AssemblyName { get; set; } = string.Empty;

    public int Quantity { get; set; }
}
