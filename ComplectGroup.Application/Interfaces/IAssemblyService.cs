using ComplectGroup.Application.DTOs;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Сервис для работы со сборками и их составом.
/// </summary>
public interface IAssemblyService
{
    Task<List<AssemblyDto>> GetAllAsync(CancellationToken cancellationToken);

    Task<AssemblyDetailDto> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task<AssemblyDto> CreateAsync(AssemblyRequest request, CancellationToken cancellationToken);

    Task<AssemblyDto> UpdateAsync(int id, AssemblyRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);

    Task AddComponentAsync(AssemblyComponentRequest request, CancellationToken cancellationToken);

    Task UpdateComponentQuantityAsync(int componentId, int quantity, CancellationToken cancellationToken);

    Task RemoveComponentAsync(int componentId, CancellationToken cancellationToken);
}
