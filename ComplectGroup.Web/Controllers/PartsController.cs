using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Infrastructure.Identity;
using ComplectGroup.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace ComplectGroup.Web.Controllers;

[Authorize]
public class PartsController : Controller
{
    private readonly IPartService _partService;
    private readonly IChapterService _chapterService;
    private readonly IPartOperationRepository _partOperationRepository;
    private readonly IWarehouseItemRepository _warehouseRepository;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<PartsController> _logger;

    public PartsController(
        IPartService partService,
        IChapterService chapterService,
        IPartOperationRepository partOperationRepository,
        IWarehouseItemRepository warehouseRepository,
        UserManager<ApplicationUser> userManager,
        ILogger<PartsController> logger)
    {
        _partService = partService;
        _chapterService = chapterService;
        _partOperationRepository = partOperationRepository;
        _warehouseRepository = warehouseRepository;
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        int? chapterId,
        string? search,
        string routeFilter = "all",
        string stockFilter = "all",
        int pageNumber = 1,
        int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        const string RouteAll = "all", RouteWith = "with", RouteWithout = "without";
        const string StockAll = "all", StockWith = "with", StockWithout = "without";

        try
        {
            var parts = await _partService.GetAllAsync(cancellationToken);
            var partIds = parts.Select(p => p.Id).ToList();

            // Маршруты: количество активных операций по каждой детали.
            var operations = partIds.Count > 0
                ? await _partOperationRepository.GetActiveByPartIdsAsync(partIds, cancellationToken)
                : new List<Domain.Entities.Planning.PartOperation>();
            var operationsByPart = operations
                .GroupBy(o => o.PartId)
                .ToDictionary(g => g.Key, g => g.Count());

            // Остатки на складе.
            var warehouse = await _warehouseRepository.GetAllAsync(cancellationToken);
            var stockByPart = warehouse
                .GroupBy(w => w.PartId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.AvailableQuantity));

            var rows = parts
                .Select(p => new PartsIndexViewModel.Row
                {
                    Id = p.Id,
                    Name = p.Name,
                    ChapterId = p.Chapter.Id,
                    ChapterName = p.Chapter.Name,
                    OperationsCount = operationsByPart.TryGetValue(p.Id, out var c) ? c : 0,
                    AvailableQuantity = stockByPart.TryGetValue(p.Id, out var s) ? s : 0,
                    IsPurchased = p.IsPurchased
                })
                .ToList();

            if (chapterId.HasValue)
                rows = rows.Where(r => r.ChapterId == chapterId.Value).ToList();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                rows = rows.Where(r => r.Name.ToLower().Contains(term)).ToList();
            }

            rows = routeFilter switch
            {
                RouteWith => rows.Where(r => r.OperationsCount > 0).ToList(),
                RouteWithout => rows.Where(r => r.OperationsCount == 0).ToList(),
                _ => rows
            };

            rows = stockFilter switch
            {
                StockWith => rows.Where(r => r.AvailableQuantity > 0).ToList(),
                StockWithout => rows.Where(r => r.AvailableQuantity == 0).ToList(),
                _ => rows
            };

            rows = rows
                .OrderBy(r => r.ChapterName)
                .ThenBy(r => r.Name)
                .ToList();

            var total = rows.Count;
            var page = Math.Max(1, pageNumber);
            var pageItems = rows
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var model = new PartsIndexViewModel
            {
                Items = pageItems,
                TotalItems = total,
                Page = page,
                PageSize = pageSize,
                ChapterId = chapterId,
                Search = search,
                RouteFilter = routeFilter,
                StockFilter = stockFilter,
                Chapters = (await _chapterService.GetAllAsync(cancellationToken))
                    .OrderBy(c => c.Name)
                    .ToList()
            };

            return View(model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке деталей");
            TempData["Error"] = "Ошибка при загрузке деталей";
            return View(new PartsIndexViewModel());
        }
    }

    [HttpGet]
    [Authorize(Policy = "CanManageParts")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        try
        {
            var chapters = await _chapterService.GetAllAsync(cancellationToken);
            ViewBag.Chapters = chapters;
            return View();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке глав");
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [Authorize(Policy = "CanManageParts")]
    public async Task<IActionResult> Create(string name, int chapterId, bool isPurchased, string? drawingCode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name) || chapterId <= 0)
        {
            ModelState.AddModelError("", "Все поля обязательны");
            return View();
        }

        try
        {
            await _partService.CreateAsync(name, chapterId, isPurchased, drawingCode, cancellationToken);
            TempData["Success"] = "Деталь успешно создана";
            return RedirectToAction(nameof(Index));
        }
        catch (KeyNotFoundException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при создании детали");
            ModelState.AddModelError("", "Ошибка при сохранении");
            return View();
        }
    }

    [HttpGet]
    [Authorize(Policy = "CanManageParts")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        try
        {
            var part = await _partService.GetByIdAsync(id, cancellationToken);
            if (part is null)
            {
                TempData["Error"] = $"Деталь с ID {id} не найдена";
                return RedirectToAction(nameof(Index));
            }

            var model = new PartFormViewModel
            {
                Id = part.Id,
                Name = part.Name,
                ChapterId = part.Chapter.Id,
                IsPurchased = part.IsPurchased,
                DrawingCode = part.DrawingCode
            };
            ViewBag.Chapters = await _chapterService.GetAllAsync(cancellationToken);
            return View("Edit", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке детали {Id}", id);
            TempData["Error"] = "Ошибка при загрузке детали";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [Authorize(Policy = "CanManageParts")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(PartFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Chapters = await _chapterService.GetAllAsync(cancellationToken);
            return View("Edit", model);
        }

        try
        {
            await _partService.UpdateAsync(
                model.Id, model.Name.Trim(), model.ChapterId, model.IsPurchased, model.DrawingCode, cancellationToken);
            TempData["Success"] = "Деталь успешно обновлена";
            return RedirectToAction(nameof(Index));
        }
        catch (KeyNotFoundException ex)
        {
            ModelState.AddModelError("", ex.Message);
            ViewBag.Chapters = await _chapterService.GetAllAsync(cancellationToken);
            return View("Edit", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при обновлении детали {Id}", model.Id);
            ModelState.AddModelError("", "Ошибка при сохранении");
            ViewBag.Chapters = await _chapterService.GetAllAsync(cancellationToken);
            return View("Edit", model);
        }
    }

    [HttpPost]
    [Authorize(Policy = "CanManageParts")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        try
        {
            await _partService.DeleteAsync(id, cancellationToken);
            TempData["Success"] = "Деталь успешно удалена";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при удалении детали");
            TempData["Error"] = "Ошибка при удалении";
        }

        return RedirectToAction(nameof(Index));
    }
}
