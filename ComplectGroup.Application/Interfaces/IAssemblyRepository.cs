using ComplectGroup.Domain.Entities;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Репозиторий для работы со сборками и их составом.
/// </summary>
public interface IAssemblyRepository
{
    Task<List<Assembly>> GetAllAsync(CancellationToken cancellationToken);

    Task<Assembly?> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task AddAsync(Assembly assembly, CancellationToken cancellationToken);

    Task UpdateAsync(Assembly assembly, CancellationToken cancellationToken);

    Task DeleteAsync(Assembly assembly, CancellationToken cancellationToken);

    Task<bool> ExistsByNameAsync(string name, int? excludeId, CancellationToken cancellationToken);

    Task<AssemblyComponent?> GetComponentByIdAsync(int componentId, CancellationToken cancellationToken);

    Task AddComponentAsync(AssemblyComponent component, CancellationToken cancellationToken);

    Task UpdateComponentAsync(AssemblyComponent component, CancellationToken cancellationToken);

    Task DeleteComponentAsync(AssemblyComponent component, CancellationToken cancellationToken);

    /// <summary>
    /// Получить строки состава других сборок, в которые входит указанная сборка.
    /// </summary>
    Task<List<AssemblyComponent>> GetParentLinksAsync(int assemblyId, CancellationToken cancellationToken);

    /// <summary>
    /// Получить строки состава, в которых участвуют указанные детали (для определения сборочной единицы).
    /// </summary>
    Task<List<AssemblyComponent>> GetComponentLinksByPartIdsAsync(
        IReadOnlyCollection<int> partIds,
        CancellationToken cancellationToken);
}
