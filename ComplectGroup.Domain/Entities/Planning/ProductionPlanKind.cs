namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Способ формирования производственного плана
/// </summary>
public enum ProductionPlanKind
{
    /// <summary>
    /// Ручной план без привязки к комплектациям
    /// </summary>
    Manual = 0,

    /// <summary>
    /// План, созданный из формы балансировки по комплектациям
    /// </summary>
    Balanced = 1
}
