namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Промежуточный (буферный) склад бригады, через который движутся
/// полуфабрикаты деталей между переделами.
/// </summary>
public class BrigadeWarehouse
{
    public int Id { get; set; }

    public int BrigadeId { get; set; }

    public Brigade Brigade { get; set; } = null!;

    /// <summary>
    /// Отображаемое название склада бригады
    /// </summary>
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Остатки полуфабрикатов на складе бригады
    /// </summary>
    public ICollection<BrigadeStockItem> StockItems { get; set; } = new List<BrigadeStockItem>();
}
