using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ComplectGroup.Infrastructure.Repositories;

/// <summary>
/// Репозиторий перемещений полуфабрикатов между складами бригад.
/// </summary>
public class BrigadeTransferRepository : IBrigadeTransferRepository
{
    private readonly AppDbContext _context;

    public BrigadeTransferRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(BrigadeTransfer transfer, CancellationToken cancellationToken)
    {
        _context.BrigadeTransfers.Add(transfer);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(BrigadeTransfer transfer, CancellationToken cancellationToken)
    {
        _context.BrigadeTransfers.Update(transfer);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<BrigadeTransfer?> GetByProgressEntryIdAsync(
        int progressEntryId,
        CancellationToken cancellationToken)
    {
        return await _context.BrigadeTransfers
            .FirstOrDefaultAsync(
                t => t.OperationProgressEntryId == progressEntryId && !t.IsReversed,
                cancellationToken);
    }

    public async Task<bool> HasHandoverAsync(
        int plannedOperationId,
        CancellationToken cancellationToken)
    {
        var totals = await GetHandoverTotalsAsync(
            new[] { plannedOperationId }, cancellationToken);

        return totals.TryGetValue(plannedOperationId, out var net) && net > 0;
    }

    public async Task<Dictionary<int, int>> GetHandoverTotalsAsync(
        IReadOnlyCollection<int> plannedOperationIds,
        CancellationToken cancellationToken)
    {
        if (plannedOperationIds.Count == 0)
            return new Dictionary<int, int>();

        var ids = plannedOperationIds.Distinct().ToList();

        var transfers = await _context.BrigadeTransfers
            .AsNoTracking()
            .Where(t => ids.Contains(t.PlannedOperationId ?? 0)
                        && !t.IsReversed
                        && (t.Kind == BrigadeTransferKind.ToFinishedGoods
                            || t.Kind == BrigadeTransferKind.ReturnFromFinishedGoods))
            .Select(t => new { t.PlannedOperationId, t.Kind, t.Quantity })
            .ToListAsync(cancellationToken);

        var totals = new Dictionary<int, int>();

        foreach (var group in transfers.GroupBy(t => t.PlannedOperationId!.Value))
        {
            var handover = group
                .Where(t => t.Kind == BrigadeTransferKind.ToFinishedGoods)
                .Sum(t => t.Quantity);
            var returned = group
                .Where(t => t.Kind == BrigadeTransferKind.ReturnFromFinishedGoods)
                .Sum(t => t.Quantity);

            totals[group.Key] = handover - returned;
        }

        return totals;
    }

    public async Task<List<BrigadeTransfer>> GetByBrigadeAsync(
        int brigadeId,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken)
    {
        var fromDate = from.Date;
        var toDate = to.Date.AddDays(1);

        return await _context.BrigadeTransfers
            .AsNoTracking()
            .Include(t => t.Part)
            .Include(t => t.FromBrigadeWarehouse)
                .ThenInclude(w => w!.Brigade)
            .Include(t => t.ToBrigadeWarehouse)
                .ThenInclude(w => w!.Brigade)
            .Where(t => t.TransferDate >= fromDate && t.TransferDate < toDate)
            .Where(t => (t.FromBrigadeWarehouse != null && t.FromBrigadeWarehouse.BrigadeId == brigadeId)
                        || (t.ToBrigadeWarehouse != null && t.ToBrigadeWarehouse.BrigadeId == brigadeId))
            .OrderByDescending(t => t.TransferDate)
            .ThenByDescending(t => t.Id)
            .ToListAsync(cancellationToken);
    }
}
