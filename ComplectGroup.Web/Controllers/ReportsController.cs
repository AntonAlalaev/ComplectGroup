using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ComplectGroup.Web.Controllers;

/// <summary>
/// Отчёты: дашборд «План / Факт», потребность и дефицит, журнал выработки.
/// </summary>
[Authorize]
public class ReportsController : Controller
{
    private readonly IProductionPlanService _planService;
    private readonly IBalancingService _balancingService;
    private readonly IBrigadePlanService _brigadePlanService;
    private readonly IOperationProgressAuditRepository _auditRepository;
    private readonly ILogger<ReportsController> _logger;

    public ReportsController(
        IProductionPlanService planService,
        IBalancingService balancingService,
        IBrigadePlanService brigadePlanService,
        IOperationProgressAuditRepository auditRepository,
        ILogger<ReportsController> logger)
    {
        _planService = planService;
        _balancingService = balancingService;
        _brigadePlanService = brigadePlanService;
        _auditRepository = auditRepository;
        _logger = logger;
    }

    // ===== ДАШБОРД «ПЛАН / ФАКТ» =====
    [HttpGet]
    public async Task<IActionResult> Dashboard(
        DateTime? from,
        DateTime? to,
        CancellationToken cancellationToken)
    {
        var (start, end) = ResolvePeriod(from, to);

        try
        {
            var plans = await _planService.GetAllAsync(cancellationToken);

            var rows = plans
                .Where(p => p.PeriodEnd >= start && p.PeriodStart <= end)
                .Where(p => p.StatusCode != 3) // закрытые не показываем в основном списке
                .OrderBy(p => p.StatusCode)
                .ThenBy(p => p.PeriodEnd)
                .Select(p => new DashboardPlanRowDto
                {
                    PlanId = p.Id,
                    PeriodStart = p.PeriodStart,
                    PeriodEnd = p.PeriodEnd,
                    Status = p.Status,
                    StatusCode = p.StatusCode,
                    Kind = p.Kind,
                    ItemsTotal = p.Items.Count,
                    ItemsOverdue = p.Items.Count(i =>
                        i.ShipmentDate.HasValue
                        && i.ShipmentDate.Value.ToDateTime(TimeOnly.MinValue) < DateTime.Today
                        && i.ProducedQuantity < i.Quantity),
                    QuantityTotal = p.Items.Sum(i => i.Quantity),
                    ProducedTotal = p.Items.Sum(i => Math.Min(i.ProducedQuantity, i.Quantity)),
                    HandedOverTotal = p.Items.Sum(i => Math.Min(i.HandedOverQuantity, i.Quantity))
                })
                .ToList();

            var brigades = await _brigadePlanService.GetBrigadesAsync(start, end, cancellationToken);

            var model = new DashboardDto
            {
                From = start,
                To = end,
                Plans = rows,
                Brigades = brigades,
                Summary = new DashboardSummaryDto
                {
                    ActivePlans = rows.Count(r => r.StatusCode == 2),
                    OverdueItems = rows.Sum(r => r.ItemsOverdue),
                    RemainingProduction = rows.Sum(r => r.RemainingProduction),
                    RemainingHandover = rows.Sum(r => r.RemainingHandover),
                    OverloadedBrigades = brigades.Count(b => b.LoadPercent > 100),
                    BrigadesWithWork = brigades.Count(b => b.OperationsCount > 0)
                }
            };

            ViewBag.From = start.ToString("yyyy-MM-dd");
            ViewBag.To = end.ToString("yyyy-MM-dd");
            return View(model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при построении дашборда");
            TempData["Error"] = "Ошибка при построении дашборда";
            return RedirectToAction("Index", "Home");
        }
    }

    // ===== ПОТРЕБНОСТЬ И ДЕФИЦИТ =====
    [HttpGet]
    public async Task<IActionResult> Deficit(
        int[] complectationIds,
        int[] chapterIds,
        bool onlyDeficit = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filter = new BalanceFilterDto
            {
                PlanPeriodStart = DateTime.Today,
                PlanPeriodEnd = DateTime.Today.AddDays(13),
                ComplectationIds = complectationIds.ToList(),
                ChapterIds = chapterIds.ToList(),
                OnlyDeficit = onlyDeficit
            };

            var result = await _balancingService.BuildAsync(filter, cancellationToken);
            return View(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при построении отчёта «Потребность и дефицит»");
            TempData["Error"] = "Ошибка при построении отчёта";
            return RedirectToAction(nameof(Dashboard));
        }
    }

    // ===== ЖУРНАЛ ИЗМЕНЕНИЙ ВЫРАБОТКИ =====
    [HttpGet]
    public async Task<IActionResult> ProgressJournal(
        DateTime? from,
        DateTime? to,
        string? userId,
        CancellationToken cancellationToken)
    {
        var today = DateTime.Today;
        var start = (from ?? today.AddDays(-13)).Date;
        var end = (to ?? today).Date;
        if (end < start)
            (start, end) = (end, start);

        try
        {
            var audits = await _auditRepository.GetForPeriodAsync(start, end, userId, cancellationToken);

            var rows = audits.Select(a => new ProgressJournalRowDto
            {
                ChangedAt = a.ChangedAt,
                Action = a.Action switch
                {
                    Domain.Entities.Planning.ProgressAuditAction.Created => "Добавление",
                    Domain.Entities.Planning.ProgressAuditAction.Updated => "Изменение",
                    Domain.Entities.Planning.ProgressAuditAction.Deleted => "Удаление",
                    _ => a.Action.ToString()
                },
                ActionCode = (int)a.Action,
                PlanId = a.PlannedOperation.ProductionPlanItem.ProductionPlanId,
                BrigadeName = a.PlannedOperation.Brigade?.Name ?? string.Empty,
                PartName = a.PlannedOperation.ProductionPlanItem.Part?.Name ?? string.Empty,
                OperationCode = a.PlannedOperation.PartOperation?.OperationType?.Code ?? string.Empty,
                OperationTypeName = a.PlannedOperation.PartOperation?.OperationType?.Name ?? string.Empty,
                EntryDate = a.EntryDate,
                OldQuantity = a.OldQuantity,
                NewQuantity = a.NewQuantity,
                OldHours = a.OldHours,
                NewHours = a.NewHours,
                UserId = a.UserId,
                Reason = a.Reason
            }).ToList();

            var users = rows
                .Select(r => r.UserId)
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Distinct()
                .OrderBy(u => u)
                .ToList();

            var model = new ProgressJournalDto
            {
                From = start,
                To = end,
                UserId = userId,
                Rows = rows,
                Users = users
            };

            ViewBag.From = start.ToString("yyyy-MM-dd");
            ViewBag.To = end.ToString("yyyy-MM-dd");
            return View(model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при загрузке журнала выработки");
            TempData["Error"] = "Ошибка при загрузке журнала выработки";
            return RedirectToAction(nameof(Dashboard));
        }
    }

    private static (DateTime Start, DateTime End) ResolvePeriod(DateTime? from, DateTime? to)
    {
        var start = (from ?? DateTime.Today.AddDays(-6)).Date;
        var end = (to ?? DateTime.Today.AddDays(13)).Date;
        if (end < start)
            (start, end) = (end, start);
        return (start, end);
    }
}
