namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Запрос на добавление строки в состав сборки.
/// Ровно одно из полей <see cref="PartId"/> / <see cref="ComponentAssemblyId"/> должно быть заполнено.
/// </summary>
public class AssemblyComponentRequest
{
    public int AssemblyId { get; set; }

    public int? PartId { get; set; }

    public int? ComponentAssemblyId { get; set; }

    public int Quantity { get; set; } = 1;
}
