using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ComplectGroup.Infrastructure.Repositories;

/// <summary>
/// Репозиторий для работы с производственными планами
/// </summary>
public class ProductionPlanRepository : IProductionPlanRepository
{
    private readonly AppDbContext _context;

    public ProductionPlanRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<ProductionPlan>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await Query()
            .OrderByDescending(p => p.PeriodStart)
            .ToListAsync(cancellationToken);
    }

    public async Task<ProductionPlan?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        // Отслеживание включено, чтобы при обновлении не возникало конфликта
        // нескольких экземпляров одной сущности (например, Brigade) в графе.
        return await _context.ProductionPlans
            .Include(p => p.Items)
                .ThenInclude(i => i.Part)
            .Include(p => p.Items)
                .ThenInclude(i => i.Complectation)
            .Include(p => p.Items)
                .ThenInclude(i => i.PlannedOperations)
                    .ThenInclude(o => o.Brigade)
            .Include(p => p.Items)
                .ThenInclude(i => i.PlannedOperations)
                    .ThenInclude(o => o.PartOperation)
                        .ThenInclude(po => po.OperationType)
            .Include(p => p.Items)
                .ThenInclude(i => i.PlannedOperations)
                    .ThenInclude(o => o.ProgressEntries)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task AddAsync(ProductionPlan plan, CancellationToken cancellationToken)
    {
        await _context.ProductionPlans.AddAsync(plan, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(ProductionPlan plan, CancellationToken cancellationToken)
    {
        _context.ProductionPlans.Update(plan);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(ProductionPlan plan, CancellationToken cancellationToken)
    {
        _context.ProductionPlans.Remove(plan);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> HasOverlappingActivePlanAsync(
        DateTime periodStart,
        DateTime periodEnd,
        int? excludeId,
        bool allowOverlap,
        CancellationToken cancellationToken)
    {
        if (allowOverlap)
            return false;

        return await _context.ProductionPlans.AnyAsync(p =>
            p.Id != (excludeId ?? 0) &&
            p.Status != ProductionPlanStatus.Closed &&
            p.PeriodStart < periodEnd &&
            p.PeriodEnd > periodStart,
            cancellationToken);
    }

    public async Task<Dictionary<(int ComplectationId, int PartId), int>> GetActivePlannedQuantitiesAsync(
        IReadOnlyCollection<int> complectationIds,
        CancellationToken cancellationToken)
    {
        if (complectationIds.Count == 0)
            return new Dictionary<(int ComplectationId, int PartId), int>();

        var ids = complectationIds.Distinct().ToList();

        var rows = await _context.ProductionPlanItems
            .AsNoTracking()
            .Where(i => i.ComplectationId.HasValue
                        && ids.Contains(i.ComplectationId.Value)
                        && i.ProductionPlan.Status != ProductionPlanStatus.Closed)
            .GroupBy(i => new { ComplectationId = i.ComplectationId!.Value, i.PartId })
            .Select(g => new
            {
                g.Key.ComplectationId,
                g.Key.PartId,
                Quantity = g.Sum(x => x.Quantity)
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            r => (r.ComplectationId, r.PartId),
            r => r.Quantity);
    }

    private IQueryable<ProductionPlan> Query()
    {
        return _context.ProductionPlans
            .AsNoTracking()
            .Include(p => p.Items)
                .ThenInclude(i => i.Part)
            .Include(p => p.Items)
                .ThenInclude(i => i.Complectation)
            .Include(p => p.Items)
                .ThenInclude(i => i.PlannedOperations)
                    .ThenInclude(o => o.Brigade)
            .Include(p => p.Items)
                .ThenInclude(i => i.PlannedOperations)
                    .ThenInclude(o => o.PartOperation)
                        .ThenInclude(po => po.OperationType)
            .Include(p => p.Items)
                .ThenInclude(i => i.PlannedOperations)
                    .ThenInclude(o => o.ProgressEntries);
    }
}
