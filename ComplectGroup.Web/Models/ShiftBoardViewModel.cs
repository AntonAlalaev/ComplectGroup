using ComplectGroup.Application.DTOs;

namespace ComplectGroup.Web.Models;

/// <summary>
/// Сменный планшет цеха: «Мой день» всех бригад одним экраном.
/// </summary>
public class ShiftBoardViewModel
{
    public DateTime Date { get; set; }

    public List<BrigadeBoardColumn> Brigades { get; set; } = new();

    // Сводка по цеху за день
    public int OperationsTotal { get; set; }
    public int OperationsBlocked { get; set; }
    public int OperationsPriority1 { get; set; }
    public int QuantityAddedToday { get; set; }
    public int AuditChangesToday { get; set; }
    public int CompletedToday { get; set; }

    public class BrigadeBoardColumn
    {
        public int BrigadeId { get; set; }
        public string BrigadeName { get; set; } = string.Empty;

        public List<BrigadePlanDto> Plans { get; set; } = new();

        /// <summary>Сколько операций в колонке.</summary>
        public int OperationsCount { get; set; }

        /// <summary>Сколько операций заблокировано (нет полуфабрикатов).</summary>
        public int BlockedCount { get; set; }

        /// <summary>Внесено выработки этой бригадой сегодня, шт.</summary>
        public int QuantityAddedToday { get; set; }
    }
}
