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
    /// Шифр чертежа сборки (пока не отображается в формах)
    /// </summary>
    public string? DrawingCode { get; set; }

    /// <summary>
    /// Покупное изделие (ПКИ): сборка не производится, а покупается целиком
    /// </summary>
    public bool IsPurchased { get; set; }

    /// <summary>
    /// Состав сборки (детали и вложенные сборки)
    /// </summary>
    public ICollection<AssemblyComponent> Components { get; set; } = new List<AssemblyComponent>();
}
