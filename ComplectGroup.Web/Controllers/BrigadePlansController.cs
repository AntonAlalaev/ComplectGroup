using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Identity;
using ComplectGroup.Infrastructure.Services;
using ComplectGroup.Web.ModelBinders;
using ComplectGroup.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ComplectGroup.Web.Controllers;

/// <summary>
/// Планы бригад: представление производственного плана по бригаде,
/// дневная выработка и движение полуфабрикатов между складами бригад.
/// Ввод выработки и сдача на склад требуют права CanReportProgress
/// с доступом к соответствующей бригаде (или ко всем).
/// </summary>
[Authorize]
public class BrigadePlansController : Controller
{
    private readonly IBrigadePlanService _brigadePlanService;
    private readonly IProductionPlanService _planService;
    private readonly IOperationProgressAuditRepository _auditRepository;
    private readonly IPermissionService _permissionService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<BrigadePlansController> _logger;

    public BrigadePlansController(
        IBrigadePlanService brigadePlanService,
        IProductionPlanService planService,
        IOperationProgressAuditRepository auditRepository,
        IPermissionService permissionService,
        UserManager<ApplicationUser> userManager,
        ILogger<BrigadePlansController> logger)
    {
        _brigadePlanService = brigadePlanService;
        _planService = planService;
        _auditRepository = auditRepository;
        _permissionService = permissionService;
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        DateTime? from,
        DateTime? to,
        CancellationToken cancellationToken)
    {
        var (start, end) = ResolvePeriod(from, to);

        try
        {
            var brigades = await _brigadePlanService.GetBrigadesAsync(start, end, cancellationToken);
            ViewBag.From = start.ToString("yyyy-MM-dd");
            ViewBag.To = end.ToString("yyyy-MM-dd");
            return View(brigades);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке планов бригад");
            TempData["Error"] = "Ошибка при загрузке планов бригад";
            ViewBag.From = start.ToString("yyyy-MM-dd");
            ViewBag.To = end.ToString("yyyy-MM-dd");
            return View(new List<ComplectGroup.Application.DTOs.BrigadeListItemDto>());
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        DateTime? from,
        DateTime? to,
        bool includeCompleted = false,
        CancellationToken cancellationToken = default)
    {
        var (start, end) = ResolvePeriod(from, to);

        try
        {
            var plan = await _brigadePlanService.GetBrigadePlanAsync(
                id, start, end, includeCompleted, cancellationToken);

            ViewBag.From = start.ToString("yyyy-MM-dd");
            ViewBag.To = end.ToString("yyyy-MM-dd");
            ViewBag.IncludeCompleted = includeCompleted;
            ViewBag.Today = DateTime.Today.ToString("yyyy-MM-dd");
            await SetReportableViewBag(id, cancellationToken);

            return View(plan);
        }
        catch (KeyNotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке плана бригады {BrigadeId}", id);
            TempData["Error"] = "Ошибка при загрузке плана бригады";
            return RedirectToAction(nameof(Index));
        }
    }

    /// <summary>
    /// Сменный планшет цеха: «Мой день» всех бригад одним экраном.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Board(DateTime? date, CancellationToken cancellationToken)
    {
        var day = (date ?? DateTime.Today).Date;

        try
        {
            var brigades = (await _brigadePlanService.GetBrigadesAsync(day, day, cancellationToken))
                .Where(b => b.OperationsCount > 0)
                .ToList();

            var columns = new List<ShiftBoardViewModel.BrigadeBoardColumn>();
            var operationsTotal = 0;
            var blockedTotal = 0;

            foreach (var brigade in brigades)
            {
                var plan = await _brigadePlanService.GetBrigadePlanAsync(
                    brigade.BrigadeId, day, day, includeCompleted: false, cancellationToken);

                var blocked = plan.Operations.Count(o => !o.IsFirstOperation && o.AvailableInput <= 0);
                operationsTotal += plan.Operations.Count;
                blockedTotal += blocked;

                columns.Add(new ShiftBoardViewModel.BrigadeBoardColumn
                {
                    BrigadeId = brigade.BrigadeId,
                    BrigadeName = brigade.Name,
                    Plans = new List<BrigadePlanDto> { plan },
                    OperationsCount = plan.Operations.Count,
                    BlockedCount = blocked
                });
            }

            var audits = await _auditRepository.GetForPeriodAsync(day, day, null, cancellationToken);
            var created = audits.Where(a => a.Action == ProgressAuditAction.Created).ToList();
            var addedQty = created.Sum(a => a.NewQuantity);

            foreach (var column in columns)
            {
                column.QuantityAddedToday = created
                    .Where(a => a.PlannedOperation.BrigadeId == column.BrigadeId)
                    .Sum(a => a.NewQuantity);
            }

            var model = new ShiftBoardViewModel
            {
                Date = day,
                Brigades = columns,
                OperationsTotal = operationsTotal,
                OperationsBlocked = blockedTotal,
                OperationsPriority1 = columns
                    .SelectMany(c => c.Plans)
                    .SelectMany(p => p.Operations)
                    .Count(o => o.Priority == 1),
                QuantityAddedToday = addedQty,
                AuditChangesToday = audits.Count(a => a.Action != ProgressAuditAction.Created),
                CompletedToday = audits
                    .Where(a => a.Action == ProgressAuditAction.Created)
                    .Select(a => a.PlannedOperationId)
                    .Distinct()
                    .Count()
            };

            ViewBag.Date = day.ToString("yyyy-MM-dd");
            await SetReportableViewBag(null, cancellationToken);
            return View(model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при построении сменного планшета");
            TempData["Error"] = "Ошибка при построении сменного планшета";
            return RedirectToAction(nameof(Index));
        }
    }

    /// <summary>
    /// Упрощённый вид для бригадира: операции на сегодня и быстрый ввод выработки.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Today(int id, CancellationToken cancellationToken)
    {
        try
        {
            var plan = await _brigadePlanService.GetBrigadePlanAsync(
                id, DateTime.Today, DateTime.Today, includeCompleted: false, cancellationToken);

            ViewBag.Today = DateTime.Today.ToString("yyyy-MM-dd");
            await SetReportableViewBag(id, cancellationToken);
            return View(plan);
        }
        catch (KeyNotFoundException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке «Мой день» для бригады {BrigadeId}", id);
            TempData["Error"] = "Ошибка при загрузке сменного задания";
            return RedirectToAction(nameof(Index));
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

            TempData["Success"] = $"Выработка добавлена: {quantity} шт / {hours:0.##} ч";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при добавлении выработки по операции {OperationId}", operationId);
            TempData["Error"] = ex.Message;
        }

        return RedirectBack(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProgress(
        int planId,
        int operationId,
        int entryId,
        int quantity,
        [ModelBinder(typeof(DecimalCommaModelBinder))] decimal hours,
        DateTime? entryDate,
        string? notes,
        string? reason,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (!await HasBrigadeAccessAsync(planId, operationId, cancellationToken))
        {
            TempData["Error"] = "Нет права изменять выработку по этой бригаде";
            return Forbid();
        }

        try
        {
            var userId = _userManager.GetUserId(User) ?? string.Empty;
            await _planService.UpdateProgressAsync(
                planId, operationId, entryId, quantity, hours, entryDate, notes, reason, userId, cancellationToken);

            TempData["Success"] = "Запись выработки изменена";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при изменении выработки {EntryId} операции {OperationId}", entryId, operationId);
            TempData["Error"] = ex.Message;
        }

        return RedirectBack(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteProgress(
        int planId,
        int operationId,
        int entryId,
        string? reason,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (!await HasBrigadeAccessAsync(planId, operationId, cancellationToken))
        {
            TempData["Error"] = "Нет права изменять выработку по этой бригаде";
            return Forbid();
        }

        try
        {
            var userId = _userManager.GetUserId(User) ?? string.Empty;
            await _planService.DeleteProgressAsync(
                planId, operationId, entryId, reason, userId, cancellationToken);

            TempData["Success"] = "Запись выработки удалена";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при удалении выработки {EntryId} операции {OperationId}", entryId, operationId);
            TempData["Error"] = ex.Message;
        }

        return RedirectBack(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Handover(
        int planId,
        int operationId,
        int quantity,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (!await HasBrigadeAccessAsync(planId, operationId, cancellationToken))
        {
            TempData["Error"] = "Нет права сдавать продукцию по этой бригаде";
            return Forbid();
        }

        try
        {
            var userId = _userManager.GetUserId(User) ?? string.Empty;
            await _planService.HandoverOperationToWarehouseAsync(
                planId, operationId, quantity, userId, cancellationToken);

            TempData["Success"] = $"Сдано на склад готовой продукции: {quantity} шт";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при сдаче операции {OperationId} плана {PlanId}", operationId, planId);
            TempData["Error"] = ex.Message;
        }

        return RedirectBack(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnFromWarehouse(
        int planId,
        int operationId,
        int quantity,
        string? notes,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (!await HasBrigadeAccessAsync(planId, operationId, cancellationToken))
        {
            TempData["Error"] = "Нет права сдавать продукцию по этой бригаде";
            return Forbid();
        }

        try
        {
            var userId = _userManager.GetUserId(User) ?? string.Empty;
            var plan = await _planService.GetByIdAsync(planId, cancellationToken);
            await _planService.ReturnFromFinishedGoodsAsync(
                planId, operationId, quantity, userId, notes, cancellationToken);

            TempData["Success"] = $"Возвращено со склада ГП на склад бригады: {quantity} шт";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Ошибка при возврате со склада ГП по операции {OperationId} плана {PlanId}",
                operationId, planId);
            TempData["Error"] = ex.Message;
        }

        return RedirectBack(returnUrl);
    }

    private IActionResult RedirectBack(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Есть ли у пользователя право CanReportProgress на бригаду операции.
    /// </summary>
    private async Task<bool> HasBrigadeAccessAsync(int planId, int operationId, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userGuid))
            return false;

        var brigadeId = await ResolveBrigadeIdAsync(planId, operationId, cancellationToken);
        if (!brigadeId.HasValue)
            return false; // операция не найдена — права нет

        return await _permissionService.CanAccessBrigadeAsync(
            userGuid, PermissionService.CanReportProgressPermission, brigadeId.Value, cancellationToken);
    }

    private async Task<int?> ResolveBrigadeIdAsync(int planId, int operationId, CancellationToken cancellationToken)
    {
        try
        {
            var plan = await _planService.GetByIdAsync(planId, cancellationToken);
            var operation = plan?.Items
                .SelectMany(i => i.PlannedOperations)
                .FirstOrDefault(o => o.Id == operationId);
            return operation?.BrigadeId;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// ViewBag для вьюх: какие бригады пользователь может фиксировать.
    /// CanReportAll = true — все; иначе ReportableBrigadeIds — список бригад.
    /// </summary>
    private async Task SetReportableViewBag(int? brigadeId, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        List<int>? accessible = null;
        if (!string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out var userGuid))
        {
            accessible = await _permissionService.GetAccessibleBrigadeIdsAsync(
                userGuid, PermissionService.CanReportProgressPermission, cancellationToken);
        }

        ViewBag.CanReportAll = accessible == null;
        ViewBag.ReportableBrigadeIds = accessible;

        if (brigadeId.HasValue)
            ViewBag.CanReportThisBrigade = accessible == null || accessible.Contains(brigadeId.Value);
    }

    private static (DateTime Start, DateTime End) ResolvePeriod(DateTime? from, DateTime? to)
    {
        var today = DateTime.Today;

        var start = (from ?? today.AddDays(-7)).Date;
        var end = (to ?? today.AddDays(14)).Date;

        if (end < start)
            (start, end) = (end, start);

        return (start, end);
    }
}
