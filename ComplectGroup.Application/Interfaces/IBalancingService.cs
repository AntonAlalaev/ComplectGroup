using ComplectGroup.Application.DTOs;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Сервис балансировки производства: строит таблицу потребности
/// и создаёт на её основе производственный план.
/// </summary>
public interface IBalancingService
{
    /// <summary>
    /// Построить таблицу балансировки по фильтру.
    /// </summary>
    Task<BalanceResultDto> BuildAsync(BalanceFilterDto filter, CancellationToken cancellationToken);

    /// <summary>
    /// Создать производственный план из введённых количеств.
    /// </summary>
    /// <returns>Идентификатор созданного плана.</returns>
    Task<int> CreatePlanAsync(BalanceSaveRequest request, CancellationToken cancellationToken);
}
