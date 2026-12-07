using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Domain.Entities.Planning;
using Microsoft.Extensions.Logging;

namespace ComplectGroup.Application.Services;

/// <summary>
/// Дашборд начальника производства: прогресс заказов в разрезе комплектаций —
/// потребность, отгрузки, план/выпуск, дефицит и статусы.
/// </summary>
public class ProductionControlService : IProductionControlService
{
    private readonly IBalancingService _balancingService;
    private readonly IProductionPlanService _planService;
    private readonly IComplectationRepository _complectationRepository;
    private readonly ILogger<ProductionControlService> _logger;

    public ProductionControlService(
        IBalancingService balancingService,
        IProductionPlanService planService,
        IComplectationRepository complectationRepository,
        ILogger<ProductionControlService> logger)
    {
        _balancingService = balancingService;
        _planService = planService;
        _complectationRepository = complectationRepository;
        _logger = logger;
    }

    public async Task<ProductionControlDto> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var today = DateTime.Today;

        // 1. Потребность/склад/планы/дефицит — через движок балансировки.
        var balance = await _balancingService.BuildAsync(new BalanceFilterDto
        {
            PlanPeriodStart = today,
            PlanPeriodEnd = today.AddDays(6),
            OnlyDeficit = false
        }, cancellationToken);

        var customers = balance.Complectations
            .GroupBy(c => c.Id)
            .ToDictionary(g => g.Key, g => g.First().Customer);

        // 2. Производство: выпущено/сдано по позициям с привязкой к комплектации.
        var plans = await _planService.GetAllAsync(cancellationToken);
        var producedByCompl = plans
            .SelectMany(p => p.Items)
            .Where(i => i.ComplectationId.HasValue)
            .GroupBy(i => i.ComplectationId!.Value)
            .ToDictionary(
                g => g.Key,
                g => new
                {
                    Produced = g.Sum(i => Math.Min(i.ProducedQuantity, i.Quantity)),
                    Handover = g.Sum(i => Math.Min(i.HandedOverQuantity, i.Quantity))
                });

        var rowsByCompl = balance.Rows
            .GroupBy(r => r.ComplectationId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // 3. Сборка строк по комплектациям.
        var complectations = new List<ComplectationProgressDto>();

        foreach (var option in balance.Complectations)
        {
            rowsByCompl.TryGetValue(option.Id, out var rows);
            rows ??= new List<BalanceRowDto>();

            if (rows.Count == 0)
                continue; // все позиции уже отгружены

            var demandRemaining = rows.Sum(r => r.RemainingQuantity);
            var shipped = rows.Sum(r => r.ShippedQuantity);
            var planned = rows.Sum(r => r.AlreadyPlannedQuantity);
            var uncovered = rows.Sum(r => Math.Max(0, r.RowDeficit - r.AlreadyPlannedQuantity));

            producedByCompl.TryGetValue(option.Id, out var progress);

            var overdue = option.ShippingDate.ToDateTime(TimeOnly.MinValue) < today;

            var dto = new ComplectationProgressDto
            {
                ComplectationId = option.Id,
                Number = option.Number,
                Customer = customers.TryGetValue(option.Id, out var customer) ? customer : string.Empty,
                ShippingDate = option.ShippingDate,
                DaysLeft = (option.ShippingDate.ToDateTime(TimeOnly.MinValue) - today).Days,
                PositionsTotal = rows.Count,
                PositionsReady = rows.Count(r => Math.Max(0, r.RowDeficit - r.AlreadyPlannedQuantity) == 0),
                PositionsDeficit = rows.Count(r => Math.Max(0, r.RowDeficit - r.AlreadyPlannedQuantity) > 0),
                DemandRemaining = demandRemaining,
                ShippedTotal = shipped,
                PlannedTotal = planned,
                ProducedTotal = progress?.Produced ?? 0,
                UncoveredTotal = uncovered
            };

            dto.Status =
                overdue ? "Overdue"
                : dto.UncoveredTotal > 0 ? "Deficit"
                : dto.ProducedTotal < dto.PlannedTotal ? "InProgress"
                : "ReadyToShip";

            complectations.Add(dto);
        }

        var statusOrder = new Dictionary<string, int>
        {
            ["Overdue"] = 0, ["Deficit"] = 1, ["InProgress"] = 2, ["ReadyToShip"] = 3
        };

        complectations = complectations
            .OrderBy(c => statusOrder.GetValueOrDefault(c.Status, 9))
            .ThenBy(c => c.ShippingDate)
            .ThenBy(c => c.Number)
            .ToList();

        var fullyShipped = (await _complectationRepository.GetAllAsync(cancellationToken))
            .Count(c => c.Status == ComplectationStatus.FullyShipped);

        _logger.LogInformation(
            "Обзор производства: заказов в таблице {Count}, полностью отгружено {FullyShipped}",
            complectations.Count, fullyShipped);

        return new ProductionControlDto
        {
            GeneratedAt = DateTime.Now,
            Complectations = complectations,
            FullyShippedCount = fullyShipped
        };
    }
}
