using ComplectGroup.Application.DTOs;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Сводка для начальника производства: прогресс в разрезе комплектаций.
/// </summary>
public interface IProductionControlService
{
    /// <summary>
    /// Прогресс по всем активным комплектациям (не отгруженным полностью,
    /// не игнорируемым): потребность, отгружено, план/выпуск, дефицит, статус.
    /// </summary>
    Task<ProductionControlDto> GetOverviewAsync(CancellationToken cancellationToken);
}
