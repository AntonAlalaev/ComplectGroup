using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ComplectGroup.Web.Controllers;

[Authorize]
public class AssembliesController : Controller
{
    private readonly IAssemblyService _assemblyService;
    private readonly IPartService _partService;
    private readonly ILogger<AssembliesController> _logger;

    public AssembliesController(
        IAssemblyService assemblyService,
        IPartService partService,
        ILogger<AssembliesController> logger)
    {
        _assemblyService = assemblyService;
        _partService = partService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        try
        {
            return View(await _assemblyService.GetAllAsync(cancellationToken));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке сборок");
            TempData["Error"] = "Ошибка при загрузке сборок";
            return View(new List<AssemblyDto>());
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        try
        {
            return View(await BuildDetailsModelAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке сборки {Id}", id);
            TempData["Error"] = "Ошибка при загрузке сборки";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpGet]
    [Authorize(Policy = "CanManageParts")]
    public IActionResult Create()
    {
        return View("Form", new AssemblyFormViewModel());
    }

    [HttpPost]
    [Authorize(Policy = "CanManageParts")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AssemblyFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View("Form", model);

        try
        {
            var assembly = await _assemblyService.CreateAsync(ToRequest(model), cancellationToken);
            TempData["Success"] = "Сборка успешно создана. Теперь добавьте детали в её состав.";
            return RedirectToAction(nameof(Details), new { id = assembly.Id });
        }
        catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is KeyNotFoundException)
        {
            ModelState.AddModelError("", ex.Message);
            return View("Form", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при создании сборки");
            ModelState.AddModelError("", "Ошибка при сохранении сборки");
            return View("Form", model);
        }
    }

    [HttpGet]
    [Authorize(Policy = "CanManageParts")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        try
        {
            var assembly = await _assemblyService.GetByIdAsync(id, cancellationToken);
            return View("Form", new AssemblyFormViewModel
            {
                Id = assembly.Id,
                Name = assembly.Name,
                Description = assembly.Description,
                DrawingCode = assembly.DrawingCode,
                IsPurchased = assembly.IsPurchased
            });
        }
        catch (KeyNotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке сборки {Id}", id);
            TempData["Error"] = "Ошибка при загрузке сборки";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [Authorize(Policy = "CanManageParts")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AssemblyFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View("Form", model);

        try
        {
            await _assemblyService.UpdateAsync(model.Id, ToRequest(model), cancellationToken);
            TempData["Success"] = "Сборка успешно обновлена";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is KeyNotFoundException)
        {
            ModelState.AddModelError("", ex.Message);
            return View("Form", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при обновлении сборки {Id}", model.Id);
            ModelState.AddModelError("", "Ошибка при сохранении сборки");
            return View("Form", model);
        }
    }

    [HttpPost]
    [Authorize(Policy = "CanManageParts")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        try
        {
            await _assemblyService.DeleteAsync(id, cancellationToken);
            TempData["Success"] = "Сборка успешно удалена";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при удалении сборки {Id}", id);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = "CanManageParts")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComponent(
        AddAssemblyComponentFormViewModel model,
        CancellationToken cancellationToken)
    {
        if (model.AssemblyId <= 0)
        {
            TempData["Error"] = "Не удалось определить сборку. Откройте страницу сборки снова.";
            return RedirectToAction(nameof(Index));
        }

        var isPart = string.Equals(model.ComponentKind, "part", StringComparison.OrdinalIgnoreCase);

        if (isPart && (!model.PartId.HasValue || model.PartId.Value <= 0))
        {
            TempData["Error"] = "Выберите деталь для добавления в сборку";
            return RedirectToAction(nameof(Details), new { id = model.AssemblyId });
        }

        if (!isPart && (!model.ComponentAssemblyId.HasValue || model.ComponentAssemblyId.Value <= 0))
        {
            TempData["Error"] = "Выберите сборку для добавления в состав";
            return RedirectToAction(nameof(Details), new { id = model.AssemblyId });
        }

        try
        {
            await _assemblyService.AddComponentAsync(new AssemblyComponentRequest
            {
                AssemblyId = model.AssemblyId,
                PartId = isPart ? model.PartId : null,
                ComponentAssemblyId = isPart ? null : model.ComponentAssemblyId,
                Quantity = model.Quantity
            }, cancellationToken);

            TempData["Success"] = "Компонент добавлен в состав сборки";
        }
        catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is KeyNotFoundException)
        {
            TempData["Error"] = ex.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при добавлении компонента в сборку {Id}", model.AssemblyId);
            TempData["Error"] = "Ошибка при добавлении компонента";
        }

        return RedirectToAction(nameof(Details), new { id = model.AssemblyId });
    }

    [HttpPost]
    [Authorize(Policy = "CanManageParts")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateComponentQuantity(
        int componentId,
        int quantity,
        int assemblyId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _assemblyService.UpdateComponentQuantityAsync(componentId, quantity, cancellationToken);
            TempData["Success"] = "Количество обновлено";
        }
        catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is KeyNotFoundException)
        {
            TempData["Error"] = ex.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при обновлении количества строки состава {ComponentId}", componentId);
            TempData["Error"] = "Ошибка при обновлении количества";
        }

        return RedirectToAction(nameof(Details), new { id = assemblyId });
    }

    [HttpPost]
    [Authorize(Policy = "CanManageParts")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveComponent(
        int componentId,
        int assemblyId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _assemblyService.RemoveComponentAsync(componentId, cancellationToken);
            TempData["Success"] = "Компонент удалён из состава сборки";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при удалении строки состава {ComponentId}", componentId);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = assemblyId });
    }

    private async Task<AssemblyDetailsViewModel> BuildDetailsModelAsync(int id, CancellationToken cancellationToken)
    {
        var assembly = await _assemblyService.GetByIdAsync(id, cancellationToken);
        var parts = await _partService.GetAllAsync(cancellationToken);
        var assemblies = await _assemblyService.GetAllAsync(cancellationToken);

        return new AssemblyDetailsViewModel
        {
            Assembly = assembly,
            PartOptions = parts
                .OrderBy(p => p.Name)
                .Select(p => new SelectListItem
                {
                    Value = p.Id.ToString(),
                    Text = $"{p.Name} ({p.Chapter.Name})"
                })
                .ToList(),
            AssemblyOptions = assemblies
                .Where(a => a.Id != id)
                .OrderBy(a => a.Name)
                .Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = a.Name
                })
                .ToList()
        };
    }

    private static AssemblyRequest ToRequest(AssemblyFormViewModel model) => new()
    {
        Name = model.Name,
        Description = model.Description,
        DrawingCode = model.DrawingCode,
        IsPurchased = model.IsPurchased
    };
}
