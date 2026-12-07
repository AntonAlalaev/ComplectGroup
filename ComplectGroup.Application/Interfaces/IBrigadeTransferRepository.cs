using ComplectGroup.Domain.Entities.Planning;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Репозиторий перемещений полуфабрикатов между складами бригад.
/// </summary>
public interface IBrigadeTransferRepository
{
    Task AddAsync(BrigadeTransfer transfer, CancellationToken cancellationToken);

    Task UpdateAsync(BrigadeTransfer transfer, CancellationToken cancellationToken);

    /// <summary>
    /// Найти перемещение, созданное по записи выработки.
    /// </summary>
    Task<BrigadeTransfer?> GetByProgressEntryIdAsync(
        int progressEntryId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Была ли по операции сдача на склад готовой продукции (сдано минус возвраты).
    /// </summary>
    Task<bool> HasHandoverAsync(
        int plannedOperationId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Чистая сданная количество по операциям (сдача на склад ГП минус возвраты).
    /// </summary>
    Task<Dictionary<int, int>> GetHandoverTotalsAsync(
        IReadOnlyCollection<int> plannedOperationIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// История перемещений по бригаде за период.
    /// </summary>
    Task<List<BrigadeTransfer>> GetByBrigadeAsync(
        int brigadeId,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken);
}
