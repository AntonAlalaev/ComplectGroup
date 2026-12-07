using ComplectGroup.Domain.Entities.Planning;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Репозиторий промежуточных складов бригад.
/// </summary>
public interface IBrigadeWarehouseRepository
{
    /// <summary>
    /// Получить склад бригады (без остатков).
    /// </summary>
    Task<BrigadeWarehouse?> GetByBrigadeIdAsync(int brigadeId, CancellationToken cancellationToken);

    /// <summary>
    /// Получить склад по идентификатору.
    /// </summary>
    Task<BrigadeWarehouse?> GetByIdAsync(int brigadeWarehouseId, CancellationToken cancellationToken);

    /// <summary>
    /// Получить склад бригады или создать его при первом обращении.
    /// </summary>
    Task<BrigadeWarehouse> GetOrCreateAsync(int brigadeId, CancellationToken cancellationToken);

    /// <summary>
    /// Получить остаток конкретной детали на складе (отслеживаемый).
    /// </summary>
    Task<BrigadeStockItem?> GetStockItemAsync(
        int brigadeWarehouseId,
        int partId,
        BrigadeStockKind kind,
        CancellationToken cancellationToken);

    /// <summary>
    /// Получить все остатки склада с деталями.
    /// </summary>
    Task<List<BrigadeStockItem>> GetStockItemsAsync(
        int brigadeWarehouseId,
        CancellationToken cancellationToken);

    Task AddStockItemAsync(BrigadeStockItem item, CancellationToken cancellationToken);

    Task UpdateStockItemAsync(BrigadeStockItem item, CancellationToken cancellationToken);
}
