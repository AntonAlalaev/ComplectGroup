using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities.Planning;
using Microsoft.Extensions.Logging;

namespace ComplectGroup.Application.Services;

/// <summary>
/// Сервис для работы с группами операций
/// </summary>
public class OperationGroupService : IOperationGroupService
{
    private readonly IOperationGroupRepository _repository;
    private readonly ILogger<OperationGroupService> _logger;

    public OperationGroupService(IOperationGroupRepository repository, ILogger<OperationGroupService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<List<OperationGroupDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var groups = await _repository.GetAllAsync(cancellationToken);
        return groups.Select(MapToDto).ToList();
    }

    public async Task<OperationGroupDto> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var group = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Группа операций с ID {id} не найдена");

        return MapToDto(group);
    }

    public async Task<OperationGroupDto> CreateAsync(OperationGroupRequest request, CancellationToken cancellationToken)
    {
        Validate(request);

        var name = request.Name.Trim();
        if (await _repository.ExistsByNameAsync(name, null, cancellationToken))
            throw new InvalidOperationException($"Группа операций с названием «{name}» уже существует");

        var group = new OperationGroup
        {
            Name = name,
            Description = NormalizeDescription(request.Description),
            SortOrder = request.SortOrder
        };

        await _repository.AddAsync(group, cancellationToken);
        _logger.LogInformation("Создана группа операций: {Name}", group.Name);

        return MapToDto(group);
    }

    public async Task<OperationGroupDto> UpdateAsync(int id, OperationGroupRequest request, CancellationToken cancellationToken)
    {
        Validate(request);

        var group = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Группа операций с ID {id} не найдена");

        var name = request.Name.Trim();
        if (await _repository.ExistsByNameAsync(name, id, cancellationToken))
            throw new InvalidOperationException($"Группа операций с названием «{name}» уже существует");

        group.Name = name;
        group.Description = NormalizeDescription(request.Description);
        group.SortOrder = request.SortOrder;

        await _repository.UpdateAsync(group, cancellationToken);
        _logger.LogInformation("Обновлена группа операций с ID {Id}: {Name}", id, group.Name);

        return MapToDto(group);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var group = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Группа операций с ID {id} не найдена");

        await _repository.DeleteAsync(group, cancellationToken);
        _logger.LogInformation("Удалена группа операций с ID {Id}", id);
    }

    private static void Validate(OperationGroupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Название группы операций обязательно");

        if (request.Name.Trim().Length > 200)
            throw new ArgumentException("Название группы операций не должно превышать 200 символов");

        if (request.Description?.Trim().Length > 1000)
            throw new ArgumentException("Описание группы операций не должно превышать 1000 символов");

        if (request.SortOrder.HasValue && (request.SortOrder.Value < 0 || request.SortOrder.Value > 9999))
            throw new ArgumentException("Номер группы должен быть от 0 до 9999");
    }

    private static string? NormalizeDescription(string? description)
    {
        var trimmed = description?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static OperationGroupDto MapToDto(OperationGroup group)
    {
        return new OperationGroupDto
        {
            Id = group.Id,
            Name = group.Name,
            Description = group.Description,
            SortOrder = group.SortOrder,
            OperationTypesCount = group.OperationTypes?.Count ?? 0
        };
    }
}
