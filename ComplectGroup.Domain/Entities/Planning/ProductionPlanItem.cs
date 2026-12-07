using ComplectGroup.Domain.Entities;

namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Позиция производственного плана (деталь, которую нужно изготовить)
/// </summary>
public class ProductionPlanItem
{
    public int Id { get; set; }

    public int ProductionPlanId { get; set; }

    public ProductionPlan ProductionPlan { get; set; } = null!;

    public int PartId { get; set; }

    public Part Part { get; set; } = null!;

    /// <summary>
    /// Количество единиц детали, планируемых к изготовлению
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// Ссылка на строку потребности / комплектации, из которой пришла позиция
    /// </summary>
    public int? SourceRequirementId { get; set; }

    /// <summary>
    /// Комплектация, из которой пришла позиция (null для ручного планирования без привязки)
    /// </summary>
    public int? ComplectationId { get; set; }

    /// <summary>
    /// Комплектация, из которой пришла позиция
    /// </summary>
    public Complectation? Complectation { get; set; }

    /// <summary>
    /// Конкретная позиция комплектации, из которой пришла строка (если строка агрегирует несколько позиций — null)
    /// </summary>
    public int? SourcePositionId { get; set; }

    /// <summary>
    /// Дата отгрузки на момент планирования (снимок)
    /// </summary>
    public DateOnly? ShipmentDate { get; set; }

    /// <summary>
    /// Приоритет изготовления: 1 — срочно, 2 — обычный, 3 — низкий.
    /// Бригады сортируют свои операции по приоритету, затем по дате отгрузки.
    /// </summary>
    public int Priority { get; set; } = 2;

    /// <summary>
    /// Плановые операции для этой позиции
    /// </summary>
    public ICollection<PlannedOperation> PlannedOperations { get; set; } = new List<PlannedOperation>();
}
