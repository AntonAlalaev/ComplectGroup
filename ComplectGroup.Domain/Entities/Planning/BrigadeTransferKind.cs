namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Тип перемещения полуфабрикатов между складами бригад и складом готовой продукции.
/// </summary>
public enum BrigadeTransferKind
{
    /// <summary>Выпуск деталей на промежуточный склад бригады.</summary>
    ProductionOutput = 0,

    /// <summary>Передача полуфабрикатов следующему переделу (бригаде).</summary>
    ToNextBrigade = 1,

    /// <summary>Сдача готовой детали на склад готовой продукции.</summary>
    ToFinishedGoods = 2,

    /// <summary>Возврат готовой детали со склада ГП на склад бригады (корректировка сдачи).</summary>
    ReturnFromFinishedGoods = 3
}
