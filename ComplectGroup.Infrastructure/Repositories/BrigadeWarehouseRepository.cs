using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ComplectGroup.Infrastructure.Repositories;

/// <summary>
/// Репозиторий промежуточных складов бригад.
/// </summary>
public class BrigadeWarehouseRepository : IBrigadeWarehouseRepository
{
    private readonly AppDbContext _context;

    public BrigadeWarehouseRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<BrigadeWarehouse?> GetByBrigadeIdAsync(
        int brigadeId,
        CancellationToken cancellationToken)
    {
        return await _context.BrigadeWarehouses
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.BrigadeId == brigadeId, cancellationToken);
    }

    public async Task<BrigadeWarehouse?> GetByIdAsync(
        int brigadeWarehouseId,
        CancellationToken cancellationToken)
    {
        return await _context.BrigadeWarehouses
            .FirstOrDefaultAsync(w => w.Id == brigadeWarehouseId, cancellationToken);
    }

    public async Task<BrigadeWarehouse> GetOrCreateAsync(
        int brigadeId,
        CancellationToken cancellationToken)
    {
        var warehouse = await _context.BrigadeWarehouses
            .FirstOrDefaultAsync(w => w.BrigadeId == brigadeId, cancellationToken);

        if (warehouse != null)
            return warehouse;

        var brigade = await _context.Brigades
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == brigadeId, cancellationToken)
            ?? throw new KeyNotFoundException($"Бригада с ID {brigadeId} не найдена");

        warehouse = new BrigadeWarehouse
        {
            BrigadeId = brigade.Id,
            Name = $"Склад бригады «{brigade.Name}»",
            IsActive = true
        };

        _context.BrigadeWarehouses.Add(warehouse);
        await _context.SaveChangesAsync(cancellationToken);

        return warehouse;
    }

    public async Task<BrigadeStockItem?> GetStockItemAsync(
        int brigadeWarehouseId,
        int partId,
        BrigadeStockKind kind,
        CancellationToken cancellationToken)
    {
        return await _context.BrigadeStockItems
            .FirstOrDefaultAsync(
                s => s.BrigadeWarehouseId == brigadeWarehouseId
                     && s.PartId == partId
                     && s.Kind == kind,
                cancellationToken);
    }

    public async Task<List<BrigadeStockItem>> GetStockItemsAsync(
        int brigadeWarehouseId,
        CancellationToken cancellationToken)
    {
        return await _context.BrigadeStockItems
            .AsNoTracking()
            .Include(s => s.Part)
                .ThenInclude(p => p.Chapter)
            .Where(s => s.BrigadeWarehouseId == brigadeWarehouseId && s.Quantity > 0)
            .OrderBy(s => s.Part.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task AddStockItemAsync(BrigadeStockItem item, CancellationToken cancellationToken)
    {
        _context.BrigadeStockItems.Add(item);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateStockItemAsync(BrigadeStockItem item, CancellationToken cancellationToken)
    {
        item.LastModifiedDate = DateTime.UtcNow;
        _context.BrigadeStockItems.Update(item);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
