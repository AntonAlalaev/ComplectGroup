using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ComplectGroup.Infrastructure.Repositories;

/// <summary>
/// Репозиторий журнала изменений дневной выработки.
/// </summary>
public class OperationProgressAuditRepository : IOperationProgressAuditRepository
{
    private readonly AppDbContext _context;

    public OperationProgressAuditRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(OperationProgressAudit audit, CancellationToken cancellationToken)
    {
        _context.OperationProgressAudits.Add(audit);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<OperationProgressAudit>> GetByOperationIdAsync(
        int plannedOperationId,
        CancellationToken cancellationToken)
    {
        return await _context.OperationProgressAudits
            .AsNoTracking()
            .Where(a => a.PlannedOperationId == plannedOperationId)
            .OrderByDescending(a => a.ChangedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<OperationProgressAudit>> GetByOperationIdsAsync(
        IReadOnlyCollection<int> plannedOperationIds,
        CancellationToken cancellationToken)
    {
        if (plannedOperationIds.Count == 0)
            return new List<OperationProgressAudit>();

        var ids = plannedOperationIds.Distinct().ToList();

        return await _context.OperationProgressAudits
            .AsNoTracking()
            .Where(a => ids.Contains(a.PlannedOperationId))
            .OrderByDescending(a => a.ChangedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<OperationProgressAudit>> GetForPeriodAsync(
        DateTime from,
        DateTime to,
        string? userId,
        CancellationToken cancellationToken)
    {
        var fromDate = from.Date;
        var toDate = to.Date.AddDays(1);

        var query = _context.OperationProgressAudits
            .AsNoTracking()
            .Include(a => a.PlannedOperation)
                .ThenInclude(o => o.PartOperation)
                    .ThenInclude(po => po.OperationType)
            .Include(a => a.PlannedOperation)
                .ThenInclude(o => o.ProductionPlanItem)
                    .ThenInclude(i => i.Part)
                        .ThenInclude(p => p.Chapter)
            .Include(a => a.PlannedOperation)
                .ThenInclude(o => o.Brigade)
            .Where(a => a.ChangedAt >= fromDate && a.ChangedAt < toDate);

        if (!string.IsNullOrWhiteSpace(userId))
            query = query.Where(a => a.UserId == userId);

        return await query
            .OrderByDescending(a => a.ChangedAt)
            .ToListAsync(cancellationToken);
    }
}
