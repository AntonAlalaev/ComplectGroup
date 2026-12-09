using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Infrastructure.Identity;
using ComplectGroup.Infrastructure.Services;
using ComplectGroup.Web.ModelBinders;
using ComplectGroup.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ComplectGroup.Web.Controllers;

[Authorize]
public class ProductionPlansController : Controller
{
    private readonly IProductionPlanService _planService;
    private readonly IPartOperationService _partOperationService;
    private readonly IPartService _partService;
    private readonly IChapterService _chapterService;
    private readonly IPermissionService _permissionService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<ProductionPlansController> _logger;

    public ProductionPlansController(
        IProductionPlanService planService,
        IPartOperationService partOperationService,
        IPartService partService,
        IChapterService chapterService,
        IPermissionService permissionService,
        UserManager<ApplicationUser> userManager,
        ILogger<ProductionPlansController> logger)
    {
        _planService = planService;
        _partOperationService = partOperationService;
        _partService = partService;
        _chapterService = chapterService;
        _permissionService = permissionService;
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        try
        {
            return View(await _planService.GetAllAsync(cancellationToken));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке производственных планов");
            TempData["Error"] = "Ошибка при загрузке планов";
            return View(new List<ProductionPlanDto>());
        }
    }

    [HttpGet]
    public IActionResult Create()
    {
        var today = DateTime.Today;
        var start = today.AddDays(-(int)today.DayOfWeek + (int)DayOfWeek.Monday);
        if (start > today) start = start.AddDays(-7);
        var end = start.AddDays(6);

        ViewBag.PeriodStart = start.ToString("yyyy-MM-dd");
        ViewBag.PeriodEnd = end.ToString("yyyy-MM-dd");
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> Create(
        DateTime periodStart,
        DateTime periodEnd,
        string? notes,
        bool allowOverlap,
        CancellationToken cancellationToken)
    {
        try
        {
            var plan = await _planService.CreateAsync(periodStart, periodEnd, notes, allowOverlap, cancellationToken);
            TempData["Success"] = "Производственный план создан";
            return RedirectToAction(nameof(Details), new { id = plan.Id });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при создании плана");
            TempData["Error"] = ex.Message;
            ViewBag.PeriodStart = periodStart.ToString("yyyy-MM-dd");
            ViewBag.PeriodEnd = periodEnd.ToString("yyyy-MM-dd");
            ViewBag.Notes = notes;
            ViewBag.AllowOverlap = allowOverlap;
            return View();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        int? chapterId,
        string? search,
        CancellationToken cancellationToken)
    {
        try
        {
            // Для скрытия форм ввода выработки: какие бригады доступны пользователю.
            var userId = _userManager.GetUserId(User);
            List<int>? accessible = null;
            if (!string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out var userGuid))
            {
                accessible = await _permissionService.GetAccessibleBrigadeIdsAsync(
                    userGuid, PermissionService.CanReportProgressPermission, cancellationToken);
            }
            ViewBag.CanReportAll = accessible == null;
            ViewBag.ReportableBrigadeIds = accessible ?? new List<int>();
            var plan = await _planService.GetByIdAsync(id, cancellationToken);
            ViewBag.Parts = await _partService.GetAllAsync(cancellationToken);
            ViewBag.PartSummaries = await _partOperationService.GetPartSummariesAsync(chapterId, search, cancellationToken);
            ViewBag.Chapters = await _chapterService.GetAllAsync(cancellationToken);
            ViewBag.ChapterId = chapterId;
            ViewBag.Search = search;
            return View(plan);
        }
        catch (KeyNotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке плана {Id}", id);
            TempData["Error"] = "Ошибка при загрузке плана";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> AddItem(
        int planId,
        int partId,
        int quantity,
        int? sourceRequirementId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _planService.AddItemAsync(planId, partId, quantity, sourceRequirementId, cancellationToken);
            TempData["Success"] = "Позиция добавлена в план";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при добавлении позиции в план {PlanId}", planId);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> SaveItems(
        int planId,
        List<int> selectedPartIds,
        List<int> selectedQuantities,
        CancellationToken cancellationToken)
    {
        try
        {
            await _planService.ReplaceItemsAsync(planId, selectedPartIds ?? new List<int>(), selectedQuantities ?? new List<int>(), cancellationToken);
            TempData["Success"] = "Позиции плана сохранены";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при сохранении позиций плана {PlanId}", planId);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> RemoveItem(int planId, int itemId, CancellationToken cancellationToken)
    {
        try
        {
            await _planService.RemoveItemAsync(planId, itemId, cancellationToken);
            TempData["Success"] = "Позиция удалена";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при удалении позиции {ItemId} из плана {PlanId}", itemId, planId);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> Approve(int planId, CancellationToken cancellationToken)
    {
        try
        {
            await _planService.ApproveAsync(planId, cancellationToken);
            TempData["Success"] = "План утверждён";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при утверждении плана {PlanId}", planId);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> Start(int planId, CancellationToken cancellationToken)
    {
        try
        {
            await _planService.StartAsync(planId, cancellationToken);
            TempData["Success"] = "План переведён в работу";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при переводе плана {PlanId} в работу", planId);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    /// <summary>
    /// Экспорт плана в Excel (план по бригадам и операциям).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ExportPlan(int planId, CancellationToken cancellationToken)
    {
        try
        {
            var plan = await _planService.GetByIdAsync(planId, cancellationToken);

            using var package = new OfficeOpenXml.ExcelPackage();
            var ws = package.Workbook.Worksheets.Add($"План #{plan.Id}");

            ws.Cells[1, 1].Value = $"Производственный план #{plan.Id}";
            ws.Cells[1, 1].Style.Font.Bold = true;
            ws.Cells[1, 1].Style.Font.Size = 14;
            ws.Cells[2, 1].Value = $"Период: {plan.PeriodStart:dd.MM.yyyy} – {plan.PeriodEnd:dd.MM.yyyy} · Статус: {plan.Status}";

            var headers = new[]
            {
                "Деталь", "Раздел", "Комплектация", "Дата отгрузки", "Приоритет",
                "Бригада", "Операция", "№",
                "План, шт", "План, ч", "Факт, шт", "Факт, ч", "Остаток, шт", "Статус"
            };
            for (var c = 0; c < headers.Length; c++)
                ws.Cells[4, c + 1].Value = headers[c];
            using (var range = ws.Cells[4, 1, 4, headers.Length])
            {
                range.Style.Font.Bold = true;
                range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(248, 249, 250));
            }

            var row = 5;
            foreach (var item in plan.Items.OrderBy(i => i.Priority).ThenBy(i => i.ShipmentDate))
            {
                foreach (var op in item.PlannedOperations)
                {
                    ws.Cells[row, 1].Value = item.PartName;
                    ws.Cells[row, 2].Value = item.ChapterName;
                    ws.Cells[row, 3].Value = item.ComplectationNumber ?? string.Empty;
                    ws.Cells[row, 4].Value = item.ShipmentDate?.ToString("dd.MM.yyyy") ?? string.Empty;
                    ws.Cells[row, 5].Value = item.Priority switch
                    {
                        1 => "срочно",
                        3 => "низкий",
                        _ => "обычный"
                    };
                    ws.Cells[row, 6].Value = op.BrigadeName;
                    ws.Cells[row, 7].Value = $"{op.OperationTypeCode} — {op.OperationTypeName}";
                    ws.Cells[row, 8].Value = op.Id;
                    ws.Cells[row, 9].Value = op.PlannedQuantity;
                    ws.Cells[row, 10].Value = op.PlannedHours;
                    ws.Cells[row, 11].Value = op.ActualQuantity ?? 0;
                    ws.Cells[row, 12].Value = op.ActualHours ?? 0;
                    ws.Cells[row, 13].Value = Math.Max(0, op.PlannedQuantity - (op.ActualQuantity ?? 0));
                    ws.Cells[row, 14].Value = op.Status;
                    row++;
                }
            }

            ws.Cells[ws.Dimension.Address].AutoFitColumns();

            var bytes = package.GetAsByteArray();
            return File(bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"plan-{plan.Id}-{DateTime.Today:yyyyMMdd}.xlsx");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при экспорте плана {PlanId}", planId);
            TempData["Error"] = "Ошибка при экспорте плана";
            return RedirectToAction(nameof(Details), new { id = planId });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> Close(int planId, bool allowIncomplete, CancellationToken cancellationToken)
    {
        try
        {
            var summary = await _planService.CloseAsync(planId, allowIncomplete, cancellationToken);

            if (summary.ItemsIncomplete == 0)
                TempData["Success"] = $"План закрыт. Все позиции выполнены и сданы ({summary.ItemsTotal} поз.).";
            else
                TempData["Warning"] = $"План закрыт с остатками: позиций выполнено полностью {summary.ItemsComplete} из {summary.ItemsTotal}, " +
                                      $"не выпущено {summary.RemainingProduction} шт, не сдано {summary.RemainingHandover} шт. " +
                                      $"Используйте «Перебалансировать остаток», чтобы перенести невыполненное в новый план.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при закрытии плана {PlanId}", planId);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> SetItemPriority(
        int planId,
        int itemId,
        int priority,
        CancellationToken cancellationToken)
    {
        try
        {
            await _planService.SetItemPriorityAsync(planId, itemId, priority, cancellationToken);
            TempData["Success"] = "Приоритет позиции обновлён";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при изменении приоритета позиции {ItemId} плана {PlanId}", itemId, planId);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> CreateRemaining(
        int planId,
        DateTime periodStart,
        DateTime periodEnd,
        bool allowOverlap,
        CancellationToken cancellationToken)
    {
        try
        {
            var userId = _userManager.GetUserId(User) ?? string.Empty;
            var newPlan = await _planService.CreateRemainingPlanAsync(
                planId, periodStart, periodEnd, allowOverlap, userId, cancellationToken);

            TempData["Success"] = $"Создан план #{newPlan.Id} на остаток плана #{planId}: позиций {newPlan.Items.Count}";
            return RedirectToAction(nameof(Details), new { id = newPlan.Id });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при перебалансировке плана {PlanId}", planId);
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Details), new { id = planId });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddProgress(
        int planId,
        int operationId,
        int quantity,
        [ModelBinder(typeof(DecimalCommaModelBinder))] decimal hours,
        DateTime? entryDate,
        string? notes,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (!await HasBrigadeAccessAsync(planId, operationId, cancellationToken))
        {
            TempData["Error"] = "Нет права фиксировать сдачу по этой бригаде";
            return Forbid();
        }

        try
        {
            var userId = _userManager.GetUserId(User) ?? string.Empty;
            await _planService.AddProgressAsync(
                planId, operationId, quantity, hours, entryDate, notes, userId, cancellationToken);
            TempData["Success"] = $"Добавлено: {quantity} шт / {hours:0.##} ч";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при добавлении выработки по операции {OperationId}", operationId);
            TempData["Error"] = ex.Message;
        }

        return RedirectBack(returnUrl, planId);
    }

    private IActionResult RedirectBack(string? returnUrl, int planId)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    /// <summary>
    /// Есть ли у пользователя право CanReportProgress на бригаду операции.
    /// </summary>
    private async Task<bool> HasBrigadeAccessAsync(int planId, int operationId, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userGuid))
            return false;

        int? brigadeId = null;
        try
        {
            var plan = await _planService.GetByIdAsync(planId, cancellationToken);
            brigadeId = plan?.Items
                .SelectMany(i => i.PlannedOperations)
                .FirstOrDefault(o => o.Id == operationId)?.BrigadeId;
        }
        catch
        {
            // ignore
        }

        if (!brigadeId.HasValue)
            return false;

        return await _permissionService.CanAccessBrigadeAsync(
            userGuid, PermissionService.CanReportProgressPermission, brigadeId.Value, cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "CanManagePlans")]
    public async Task<IActionResult> SkipOperation(
        int planId,
        int operationId,
        string reason,
        CancellationToken cancellationToken)
    {
        try
        {
            var userId = _userManager.GetUserId(User) ?? string.Empty;
            await _planService.SkipOperationAsync(planId, operationId, reason, userId, cancellationToken);
            TempData["Success"] = "Операция пропущена";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при пропуске операции {OperationId}", operationId);
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = planId });
    }

    [HttpGet]
    public async Task<IActionResult> Consolidated(int id, CancellationToken cancellationToken)
    {
        try
        {
            // Для скрытия форм ввода выработки: какие бригады доступны пользователю.
            var userId = _userManager.GetUserId(User);
            List<int>? accessible = null;
            if (!string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out var userGuid))
            {
                accessible = await _permissionService.GetAccessibleBrigadeIdsAsync(
                    userGuid, PermissionService.CanReportProgressPermission, cancellationToken);
            }
            ViewBag.CanReportAll = accessible == null;
            ViewBag.ReportableBrigadeIds = accessible ?? new List<int>();

            return View(await _planService.GetByIdAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке сводного плана {Id}", id);
            TempData["Error"] = "Ошибка при загрузке сводного плана";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Workload(
        DateTime? from,
        DateTime? to,
        CancellationToken cancellationToken)
    {
        try
        {
            var start = (from ?? DateTime.Today.AddDays(-7)).Date;
            var end = (to ?? DateTime.Today).Date.AddDays(1);

            var workload = await _planService.GetWorkloadByBrigadeAsync(start, end, cancellationToken);
            ViewBag.From = start.ToString("yyyy-MM-dd");
            ViewBag.To = end.AddDays(-1).ToString("yyyy-MM-dd");
            return View(workload);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при расчёте трудоёмкости по бригадам");
            TempData["Error"] = "Ошибка при расчёте трудоёмкости";
            return View(new List<BrigadeWorkloadDto>());
        }
    }
}
