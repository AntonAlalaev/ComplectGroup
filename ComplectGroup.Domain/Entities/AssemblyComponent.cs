namespace ComplectGroup.Domain.Entities;

/// <summary>
/// Строка состава сборки: деталь или вложенная сборка с количеством.
/// Ровно одно из полей <see cref="PartId"/> / <see cref="ComponentAssemblyId"/> должно быть заполнено.
/// </summary>
public class AssemblyComponent
{
    /// <summary>
    /// Идентификатор строки состава
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Сборка, в состав которой входит строка
    /// </summary>
    public int AssemblyId { get; set; }

    /// <summary>
    /// Сборка, в состав которой входит строка
    /// </summary>
    public Assembly Assembly { get; set; } = null!;

    /// <summary>
    /// Идентификатор детали, если строка описывает деталь
    /// </summary>
    public int? PartId { get; set; }

    /// <summary>
    /// Деталь, входящая в сборку
    /// </summary>
    public Part? Part { get; set; }

    /// <summary>
    /// Идентификатор вложенной сборки, если строка описывает сборку
    /// </summary>
    public int? ComponentAssemblyId { get; set; }

    /// <summary>
    /// Вложенная сборка
    /// </summary>
    public Assembly? ComponentAssembly { get; set; }

    /// <summary>
    /// Количество деталей или сборок в составе
    /// </summary>
    public int Quantity { get; set; } = 1;
}
