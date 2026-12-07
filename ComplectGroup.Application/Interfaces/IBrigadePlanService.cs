using ComplectGroup.Application.DTOs;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Планы бригад как представление поверх производственных планов.
/// </summary>
public interface IBrigadePlanService
{
    /// <summary>
    /// Список бригад с загрузкой за период.
    /// </summary>
    Task<List<BrigadeListItemDto>> GetBrigadesAsync(
        DateTime periodStart,
        DateTime periodEnd,
        CancellationToken cancellationToken);

    /// <summary>
    /// Карточка бригады: операции, дневная выработка, склад и история перемещений.
    /// </summary>
    Task<BrigadePlanDto> GetBrigadePlanAsync(
        int brigadeId,
        DateTime periodStart,
        DateTime periodEnd,
        bool includeCompleted,
        CancellationToken cancellationToken);
}
