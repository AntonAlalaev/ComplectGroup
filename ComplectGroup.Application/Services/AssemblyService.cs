using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace ComplectGroup.Application.Services;

/// <summary>
/// Сервис для работы со сборками и их составом.
/// </summary>
public class AssemblyService : IAssemblyService
{
    private readonly IAssemblyRepository _repository;
    private readonly IPartRepository _partRepository;
    private readonly ILogger<AssemblyService> _logger;

    public AssemblyService(
        IAssemblyRepository repository,
        IPartRepository partRepository,
        ILogger<AssemblyService> logger)
    {
        _repository = repository;
        _partRepository = partRepository;
        _logger = logger;
    }

    public async Task<List<AssemblyDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var assemblies = await _repository.GetAllAsync(cancellationToken);
        return assemblies.Select(MapToSummary).ToList();
    }

    public async Task<AssemblyDetailDto> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var assembly = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Сборка с ID {id} не найдена");

        var parentLinks = await _repository.GetParentLinksAsync(id, cancellationToken);

        return new AssemblyDetailDto
        {
            Id = assembly.Id,
            Name = assembly.Name,
            Description = assembly.Description,
            DrawingCode = assembly.DrawingCode,
            IsPurchased = assembly.IsPurchased,
            Components = assembly.Components
                .OrderBy(c => c.PartId.HasValue ? 0 : 1)
                .ThenBy(c => c.Part?.Name ?? c.ComponentAssembly?.Name)
                .Select(MapToComponent)
                .ToList(),
            UsedIn = parentLinks
                .Where(c => c.Assembly != null)
                .Select(c => new AssemblyUsageDto
                {
                    AssemblyId = c.AssemblyId,
                    AssemblyName = c.Assembly.Name,
                    Quantity = c.Quantity
                })
                .OrderBy(u => u.AssemblyName)
                .ToList()
        };
    }

    public async Task<AssemblyDto> CreateAsync(AssemblyRequest request, CancellationToken cancellationToken)
    {
        ValidateAssembly(request);

        var name = request.Name.Trim();
        if (await _repository.ExistsByNameAsync(name, null, cancellationToken))
            throw new InvalidOperationException($"Сборка с названием «{name}» уже существует");

        var assembly = new Assembly
        {
            Name = name,
            Description = NormalizeDescription(request.Description),
            DrawingCode = NormalizeDescription(request.DrawingCode),
            IsPurchased = request.IsPurchased
        };

        await _repository.AddAsync(assembly, cancellationToken);
        _logger.LogInformation("Создана сборка: {Name}", assembly.Name);

        return MapToSummary(assembly);
    }

    public async Task<AssemblyDto> UpdateAsync(int id, AssemblyRequest request, CancellationToken cancellationToken)
    {
        ValidateAssembly(request);

        var assembly = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Сборка с ID {id} не найдена");

        var name = request.Name.Trim();
        if (await _repository.ExistsByNameAsync(name, id, cancellationToken))
            throw new InvalidOperationException($"Сборка с названием «{name}» уже существует");

        assembly.Name = name;
        assembly.Description = NormalizeDescription(request.Description);
        assembly.DrawingCode = NormalizeDescription(request.DrawingCode);
        assembly.IsPurchased = request.IsPurchased;

        await _repository.UpdateAsync(assembly, cancellationToken);
        _logger.LogInformation("Обновлена сборка с ID {Id}: {Name}", id, assembly.Name);

        return MapToSummary(assembly);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var assembly = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Сборка с ID {id} не найдена");

        await _repository.DeleteAsync(assembly, cancellationToken);
        _logger.LogInformation("Удалена сборка с ID {Id}", id);
    }

    public async Task AddComponentAsync(AssemblyComponentRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            throw new ArgumentException("Количество должно быть больше нуля");

        var hasPart = request.PartId.HasValue && request.PartId.Value > 0;
        var hasAssembly = request.ComponentAssemblyId.HasValue && request.ComponentAssemblyId.Value > 0;

        if (hasPart == hasAssembly)
            throw new ArgumentException("Нужно выбрать деталь или сборку (ровно один компонент)");

        var assembly = await _repository.GetByIdAsync(request.AssemblyId, cancellationToken)
            ?? throw new KeyNotFoundException($"Сборка с ID {request.AssemblyId} не найдена");

        var component = new AssemblyComponent
        {
            AssemblyId = assembly.Id,
            Quantity = request.Quantity
        };

        if (hasPart)
        {
            var partId = request.PartId!.Value;
            var part = await _partRepository.GetByIdAsync(partId, cancellationToken)
                ?? throw new KeyNotFoundException($"Деталь с ID {partId} не найдена");

            if (assembly.Components.Any(c => c.PartId == partId))
                throw new InvalidOperationException($"Деталь «{part.Name}» уже входит в состав сборки");

            component.PartId = partId;
        }
        else
        {
            var componentAssemblyId = request.ComponentAssemblyId!.Value;

            if (componentAssemblyId == assembly.Id)
                throw new ArgumentException("Сборка не может входить сама в себя");

            var childAssembly = await _repository.GetByIdAsync(componentAssemblyId, cancellationToken)
                ?? throw new KeyNotFoundException($"Сборка с ID {componentAssemblyId} не найдена");

            if (assembly.Components.Any(c => c.ComponentAssemblyId == componentAssemblyId))
                throw new InvalidOperationException($"Сборка «{childAssembly.Name}» уже входит в состав");

            var allAssemblies = await _repository.GetAllAsync(cancellationToken);
            if (ReachesAssembly(allAssemblies, componentAssemblyId, assembly.Id))
                throw new InvalidOperationException(
                    $"Нельзя добавить сборку «{childAssembly.Name}»: это создаст циклическую зависимость");

            component.ComponentAssemblyId = componentAssemblyId;
        }

        await _repository.AddComponentAsync(component, cancellationToken);
        _logger.LogInformation(
            "В сборку {AssemblyId} добавлен компонент: деталь {PartId}, сборка {ComponentAssemblyId}, количество {Quantity}",
            request.AssemblyId,
            request.PartId,
            request.ComponentAssemblyId,
            request.Quantity);
    }

    public async Task UpdateComponentQuantityAsync(int componentId, int quantity, CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            throw new ArgumentException("Количество должно быть больше нуля");

        var component = await _repository.GetComponentByIdAsync(componentId, cancellationToken)
            ?? throw new KeyNotFoundException($"Строка состава с ID {componentId} не найдена");

        component.Quantity = quantity;
        await _repository.UpdateComponentAsync(component, cancellationToken);
    }

    public async Task RemoveComponentAsync(int componentId, CancellationToken cancellationToken)
    {
        var component = await _repository.GetComponentByIdAsync(componentId, cancellationToken)
            ?? throw new KeyNotFoundException($"Строка состава с ID {componentId} не найдена");

        await _repository.DeleteComponentAsync(component, cancellationToken);
        _logger.LogInformation("Из сборки {AssemblyId} удалена строка состава {ComponentId}", component.AssemblyId, componentId);
    }

    private static void ValidateAssembly(AssemblyRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Название сборки обязательно");

        if (request.Name.Trim().Length > 255)
            throw new ArgumentException("Название сборки не должно превышать 255 символов");

        if (request.Description?.Trim().Length > 1000)
            throw new ArgumentException("Описание сборки не должно превышать 1000 символов");
    }

    private static string? NormalizeDescription(string? description)
    {
        var trimmed = description?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static bool ReachesAssembly(List<Assembly> assemblies, int startAssemblyId, int targetAssemblyId)
    {
        var visited = new HashSet<int>();
        var stack = new Stack<int>();
        stack.Push(startAssemblyId);

        while (stack.Count > 0)
        {
            var currentId = stack.Pop();

            if (currentId == targetAssemblyId)
                return true;

            if (!visited.Add(currentId))
                continue;

            var current = assemblies.FirstOrDefault(a => a.Id == currentId);
            if (current == null)
                continue;

            foreach (var childId in current.Components
                         .Where(c => c.ComponentAssemblyId.HasValue)
                         .Select(c => c.ComponentAssemblyId!.Value))
            {
                stack.Push(childId);
            }
        }

        return false;
    }

    private static AssemblyDto MapToSummary(Assembly assembly)
    {
        var components = assembly.Components ?? new List<AssemblyComponent>();

        return new AssemblyDto
        {
            Id = assembly.Id,
            Name = assembly.Name,
            Description = assembly.Description,
            DrawingCode = assembly.DrawingCode,
            IsPurchased = assembly.IsPurchased,
            ComponentsCount = components.Count,
            PartsCount = components.Count(c => c.PartId.HasValue),
            SubAssembliesCount = components.Count(c => c.ComponentAssemblyId.HasValue)
        };
    }

    private static AssemblyComponentDto MapToComponent(AssemblyComponent component)
    {
        return new AssemblyComponentDto
        {
            Id = component.Id,
            AssemblyId = component.AssemblyId,
            Quantity = component.Quantity,
            IsPart = component.PartId.HasValue,
            PartId = component.PartId,
            PartName = component.Part?.Name,
            PartChapterName = component.Part?.Chapter?.Name,
            ComponentAssemblyId = component.ComponentAssemblyId,
            ComponentAssemblyName = component.ComponentAssembly?.Name
        };
    }
}
