namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Прогресс по одной комплектации (заказу) для дашборда начальника производства.
/// </summary>
public class ComplectationProgressDto
{
    public int ComplectationId { get; set; }
    public string Number { get; set; } = string.Empty;
    public string Customer { get; set; } = string.Empty;
    public DateOnly ShippingDate { get; set; }

    /// <summary>Дней до отгрузки (отрицательное — просрочка).</summary>
    public int DaysLeft { get; set; }

    /// <summary>Позиций (комплектация + деталь) в заказе.</summary>
    public int PositionsTotal { get; set; }

    /// <summary>Позиций, полностью покрытых складом и планами.</summary>
    public int PositionsReady { get; set; }

    /// <summary>Позиций с непокрытым дефицитом (нужен новый план или закупка).</summary>
    public int PositionsDeficit { get; set; }

    /// <summary>Осталось отгрузить клиенту, шт.</summary>
    public int DemandRemaining { get; set; }

    /// <summary>Уже отгружено клиенту, шт.</summary>
    public int ShippedTotal { get; set; }

    /// <summary>Запланировано в активных планах, шт.</summary>
    public int PlannedTotal { get; set; }

    /// <summary>Выпущено в активных планах, шт (минимум по операциям).</summary>
    public int ProducedTotal { get; set; }

    /// <summary>Дефицит, не покрытый складом и планами, шт.</summary>
    public int UncoveredTotal { get; set; }

    /// <summary>Статус: Overdue / Deficit / InProgress / ReadyToShip.</summary>
    public string Status { get; set; } = string.Empty;
}

/// <summary>
/// Обзор производства для начальника.
/// </summary>
public class ProductionControlDto
{
    public DateTime GeneratedAt { get; set; }
    public List<ComplectationProgressDto> Complectations { get; set; } = new();

    /// <summary>Заказов полностью отгружено (вне таблицы).</summary>
    public int FullyShippedCount { get; set; }
}
