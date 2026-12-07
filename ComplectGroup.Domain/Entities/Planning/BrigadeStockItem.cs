using ComplectGroup.Domain.Entities;

namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Остаток полуфабрикатов конкретной детали на складе бригады.
/// </summary>
public class BrigadeStockItem
{
    public int Id { get; set; }

    public int BrigadeWarehouseId { get; set; }

    public BrigadeWarehouse BrigadeWarehouse { get; set; } = null!;

    public int PartId { get; set; }

    public Part Part { get; set; } = null!;

    /// <summary>
    /// Назначение остатка: полуфабрикат для следующего передела или готовая продукция.
    /// </summary>
    public BrigadeStockKind Kind { get; set; } = BrigadeStockKind.SemiFinished;

    /// <summary>
    /// Текущее количество деталей на промежуточном складе, шт.
    /// </summary>
    public int Quantity { get; set; }

    public DateTime LastModifiedDate { get; set; } = DateTime.UtcNow;
}
