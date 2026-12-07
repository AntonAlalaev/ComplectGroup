namespace ComplectGroup.Web.Models;

/// <summary>
/// Карточка движения детали на складе: приход/отгрузка единым списком
/// с бегущим остатком.
/// </summary>
public class WarehousePartMovementViewModel
{
    public int PartId { get; set; }
    public string PartName { get; set; } = string.Empty;
    public string ChapterName { get; set; } = string.Empty;

    public int AvailableQuantity { get; set; }
    public int ReservedQuantity { get; set; }

    public List<Entry> Entries { get; set; } = new();

    public class Entry
    {
        public DateTime Date { get; set; }
        /// <summary>Приход или Отгрузка.</summary>
        public string Type { get; set; } = string.Empty;
        public int QuantityDelta { get; set; }
        /// <summary>Остаток на складе после операции.</summary>
        public int BalanceAfter { get; set; }
        /// <summary>Источник/назначение: план, поставщик, комплектация и т.д.</summary>
        public string Details { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
    }
}
