namespace ComplectGroup.Web.Models;

/// <summary>
/// Модель формы добавления компонента в состав сборки.
/// </summary>
public class AddAssemblyComponentFormViewModel
{
    public int AssemblyId { get; set; }

    /// <summary>
    /// Тип компонента: "part" — деталь, "assembly" — сборка.
    /// </summary>
    public string ComponentKind { get; set; } = "part";

    public int? PartId { get; set; }

    public int? ComponentAssemblyId { get; set; }

    public int Quantity { get; set; } = 1;
}
