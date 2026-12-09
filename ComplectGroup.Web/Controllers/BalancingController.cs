using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ComplectGroup.Web.Controllers;

/// <summary>
/// Форма ручной балансировки производства и создание плана.
/// </summary>
[Authorize]
public class BalancingController : Controller
{
    private readonly IBalancingService _balancingService;
    private readonly ILogger<BalancingController> _logger;

    public BalancingController(
        IBalancingService balancingService,
        ILogger<BalancingController> logger)
    {
        _balancingService = balancingService;
        _logger = logger;
    }

    /// <summary>
    /// Форма балансировки.
    /// mode = "brigades"  — балансировка по переделам (колонка на каждую бригаду);
    /// mode = "operations" — балансировка по операциям (группы операций, как раньше).
    /// </summary>
    [HttpGet]
    public IActionResult Index(string mode = "brigades")
    {
        ViewBag.Mode = mode == "operations" ? "operations" : "brigades";
        return View();
    }

    /// <summary>
    /// Данные таблицы балансировки по фильтру.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Data([FromBody] BalanceFilterDto filter, CancellationToken cancellationToken)
    {
        try
        {
            NormalizeFilter(filter);
            var result = await _balancingService.BuildAsync(filter, cancellationToken);
            return Json(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка расчёта балансировки");
            return BadRequest(new { error = "Не удалось рассчитать таблицу балансировки" });
        }
    }

    /// <summary>
    /// Создание производственного плана из введённых количеств.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "CanManagePlans")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([FromBody] BalanceSaveRequest request, CancellationToken cancellationToken)
    {
        try
        {
            NormalizeSaveRequest(request);

            var rows = request.Rows.Where(r => r.Quantity > 0).ToList();
            if (rows.Count == 0)
                return BadRequest(new { error = "Не выбрано ни одной позиции: укажите количество в план" });

            request.Rows = rows;
            var planId = await _balancingService.CreatePlanAsync(request, cancellationToken);
            return Json(new { planId });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message, canOverride = true });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка создания плана из балансировки");
            return StatusCode(500, new { error = "Не удалось создать план" });
        }
    }

    private static void NormalizeFilter(BalanceFilterDto filter)
    {
        var today = DateTime.Today;
        if (filter.PlanPeriodStart == default)
        {
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            filter.PlanPeriodStart = monday;
        }

        if (filter.PlanPeriodEnd == default)
            filter.PlanPeriodEnd = filter.PlanPeriodStart.AddDays(6);

        if (filter.PlanPeriodStart > filter.PlanPeriodEnd)
            (filter.PlanPeriodStart, filter.PlanPeriodEnd) = (filter.PlanPeriodEnd, filter.PlanPeriodStart);
    }

    private static void NormalizeSaveRequest(BalanceSaveRequest request)
    {
        var today = DateTime.Today;
        if (request.PlanPeriodStart == default)
        {
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            request.PlanPeriodStart = monday;
        }

        if (request.PlanPeriodEnd == default)
            request.PlanPeriodEnd = request.PlanPeriodStart.AddDays(6);

        if (request.PlanPeriodStart > request.PlanPeriodEnd)
            (request.PlanPeriodStart, request.PlanPeriodEnd) = (request.PlanPeriodEnd, request.PlanPeriodStart);
    }
}
