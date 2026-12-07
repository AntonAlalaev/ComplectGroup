namespace ComplectGroup.Domain.Entities;

/// <summary>
/// Сборочная единица. Может состоять из деталей и других сборок.
/// </summary>
public class Assembly
{
    /// <summary>
    /// Идентификатор сборки
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Название сборки
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Описание сборки
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Состав сборки (детали и вложенные сборки)
    /// </summary>
    public ICollection<AssemblyComponent> Components { get; set; } = new List<AssemblyComponent>();
}
