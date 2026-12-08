using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ComplectGroup.Infrastructure.Repositories;

/// <summary>
/// Репозиторий для работы со сборками и их составом.
/// </summary>
public class AssemblyRepository : IAssemblyRepository
{
    private readonly AppDbContext _context;

    public AssemblyRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<Assembly>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _context.Assemblies
            .AsNoTracking()
            .Include(a => a.Components)
                .ThenInclude(c => c.Part)
                    .ThenInclude(p => p!.Chapter)
            .Include(a => a.Components)
                .ThenInclude(c => c.ComponentAssembly)
            .OrderBy(a => a.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<Assembly?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Assemblies
            .AsNoTracking()
            .Include(a => a.Components)
                .ThenInclude(c => c.Part)
                    .ThenInclude(p => p!.Chapter)
            .Include(a => a.Components)
                .ThenInclude(c => c.ComponentAssembly)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
    }

    public async Task AddAsync(Assembly assembly, CancellationToken cancellationToken)
    {
        await _context.Assemblies.AddAsync(assembly, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Assembly assembly, CancellationToken cancellationToken)
    {
        await _context.Assemblies
            .Where(a => a.Id == assembly.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(a => a.Name, assembly.Name)
                .SetProperty(a => a.Description, assembly.Description)
                .SetProperty(a => a.DrawingCode, assembly.DrawingCode)
                .SetProperty(a => a.IsPurchased, assembly.IsPurchased),
                cancellationToken);
    }

    public async Task DeleteAsync(Assembly assembly, CancellationToken cancellationToken)
    {
        await _context.Assemblies
            .Where(a => a.Id == assembly.Id)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(string name, int? excludeId, CancellationToken cancellationToken)
    {
        var names = await _context.Assemblies
            .Where(a => !excludeId.HasValue || a.Id != excludeId.Value)
            .Select(a => a.Name)
            .ToListAsync(cancellationToken);

        var normalized = name.Trim();
        return names.Any(n => string.Equals(n, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<AssemblyComponent?> GetComponentByIdAsync(int componentId, CancellationToken cancellationToken)
    {
        return await _context.AssemblyComponents
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == componentId, cancellationToken);
    }

    public async Task AddComponentAsync(AssemblyComponent component, CancellationToken cancellationToken)
    {
        await _context.AssemblyComponents.AddAsync(component, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateComponentAsync(AssemblyComponent component, CancellationToken cancellationToken)
    {
        await _context.AssemblyComponents
            .Where(c => c.Id == component.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(c => c.Quantity, component.Quantity),
                cancellationToken);
    }

    public async Task DeleteComponentAsync(AssemblyComponent component, CancellationToken cancellationToken)
    {
        await _context.AssemblyComponents
            .Where(c => c.Id == component.Id)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<List<AssemblyComponent>> GetParentLinksAsync(int assemblyId, CancellationToken cancellationToken)
    {
        return await _context.AssemblyComponents
            .AsNoTracking()
            .Include(c => c.Assembly)
            .Where(c => c.ComponentAssemblyId == assemblyId)
            .OrderBy(c => c.Assembly.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<AssemblyComponent>> GetComponentLinksByPartIdsAsync(
        IReadOnlyCollection<int> partIds,
        CancellationToken cancellationToken)
    {
        if (partIds.Count == 0)
            return new List<AssemblyComponent>();

        var ids = partIds.Distinct().ToList();

        return await _context.AssemblyComponents
            .AsNoTracking()
            .Include(c => c.Assembly)
            .Where(c => c.PartId.HasValue && ids.Contains(c.PartId.Value))
            .OrderBy(c => c.Assembly.Name)
            .ToListAsync(cancellationToken);
    }
}
