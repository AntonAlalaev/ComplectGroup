using ComplectGroup.Domain.Entities.Planning;

namespace ComplectGroup.Domain.Entities;

/// <summary>
/// Транзакция приёмки товара на склад
/// Приёмка независима от комплектаций — просто поступление деталей
/// </summary>
public class ReceiptTransaction
{
    public int Id { get; set; }

    /// <summary>
    /// Деталь, которая поступила
    /// </summary>
    public int PartId { get; set; }
    public required Part Part { get; set; }

    /// <summary>
    /// Количество деталей, которые поступили
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// Дата приёмки
    /// </summary>
    public DateTime ReceiptDate { get; set; }

    /// <summary>
    /// Примечания (откуда поступило, номер документа, поставщик и т.д.)
    /// </summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>
    /// Поставщик (для закупленных у сторонних организаций деталей)
    /// </summary>
    [System.ComponentModel.DataAnnotations.StringLength(200)]
    public string? Supplier { get; set; }

    /// <summary>
    /// ID пользователя, выполнившего приёмку
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// Источник прихода (покупка, из плана, перемещение, корректировка)
    /// </summary>
    public ReceiptSource Source { get; set; } = ReceiptSource.Purchase;

    /// <summary>
    /// Ссылка на производственный план, из которого пришла деталь (если Source = FromPlan)
    /// </summary>
    public int? ProductionPlanId { get; set; }

    public ProductionPlan? ProductionPlan { get; set; }
}
