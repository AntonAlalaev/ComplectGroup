using ComplectGroup.Domain.Entities.Planning;

namespace ComplectGroup.Domain.Entities;

public class Part
{
    /// <summary>
    /// Идентификатор детали
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Название детали
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Раздел комплектации в который входит деталь
    /// </summary>
    public required Chapter Chapter { get; set; }

    /// <summary>
    /// Шифр чертежа детали (пока не отображается в формах)
    /// </summary>
    public string? DrawingCode { get; set; }

    /// <summary>
    /// Покупное изделие (ПКИ): деталь не производится, а покупается
    /// </summary>
    public bool IsPurchased { get; set; }

    /// <summary>
    /// Технологический маршрут детали (операции по бригадам)
    /// </summary>
    public ICollection<PartOperation> Operations { get; set; } = new List<PartOperation>();
}