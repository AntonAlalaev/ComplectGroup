namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Назначение остатка на складе бригады.
/// </summary>
public enum BrigadeStockKind
{
    /// <summary>Полуфабрикат, ожидающий следующего передела.</summary>
    SemiFinished = 0,

    /// <summary>Готовая продукция, ожидающая сдачи на склад ГП.</summary>
    Finished = 1
}
