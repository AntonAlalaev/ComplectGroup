using ComplectGroup.Application.DTOs;

namespace ComplectGroup.Application.Interfaces;

/// <summary>
/// Сервис для работы с группами операций
/// </summary>
public interface IOperationGroupService
{
    Task<List<OperationGroupDto>> GetAllAsync(CancellationToken cancellationToken);

    Task<OperationGroupDto> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task<OperationGroupDto> CreateAsync(OperationGroupRequest request, CancellationToken cancellationToken);

    Task<OperationGroupDto> UpdateAsync(int id, OperationGroupRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
