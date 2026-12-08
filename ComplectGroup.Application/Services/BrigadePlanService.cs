using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities.Planning;
using Microsoft.Extensions.Logging;

namespace ComplectGroup.Application.Services;

/// <summary>
/// Формирует планы бригад как представление поверх производственных планов.
/// </summary>
public class BrigadePlanService : IBrigadePlanService
{
    private readonly IBrigadeRepository _brigadeRepository;
    private readonly IProductionPlanRepository _planRepository;
    private readonly IBrigadeStockService _stockService;
    private readonly IBrigadeTransferRepository _transferRepository;
    private readonly IOperationProgressAuditRepository _auditRepository;
    private readonly ILogger<BrigadePlanService> _logger;

    public BrigadePlanService(
        IBrigadeRepository brigadeRepository,
        IProductionPlanRepository planRepository,
        IBrigadeStockService stockService,
        IBrigadeTransferRepository transferRepository,
        IOperationProgressAuditRepository auditRepository,
        ILogger<BrigadePlanService> logger)
    {
        _brigadeRepository = brigadeRepository;
        _planRepository = planRepository;
        _stockService = stockService;
        _transferRepository = transferRepository;
        _auditRepository = auditRepository;
        _logger = logger;
    }

    public async Task<List<BrigadeListItemDto>> GetBrigadesAsync(
        DateTime periodStart,
        DateTime periodEnd,
        CancellationToken cancellationToken)
    {
        var brigades = await _brigadeRepository.GetAllAsync(cancellationToken);
        var plans = await _planRepository.GetAllAsync(cancellationToken);
        var relevantPlans = FilterPlans(plans, periodStart, periodEnd);
        var today = DateTime.Today;

        var result = new List<BrigadeListItemDto>();

        // Сортировка: без номера — в начале (по Id), затем по номеру бригады.
        foreach (var brigade in brigades.Where(b => b.IsActive)
                     .OrderBy(b => b.SortOrder.HasValue ? 1 : 0)
                     .ThenBy(b => b.SortOrder ?? 0)
                     .ThenBy(b => b.Id))
        {
            var operations = relevantPlans
                .SelectMany(p => p.Items)
                .SelectMany(i => i.PlannedOperations)
                .Where(o => o.BrigadeId == brigade.Id)
                .ToList();

            var workingDays = CountWorkingDays(
                periodStart, periodEnd, brigade.WorkingDaysPerWeek);
            var fundMinutes = brigade.ShiftMinutes
                              * brigade.ShiftsPerDay
                              * workingDays
                              * Math.Max(1, brigade.Headcount);

            var plannedHours = operations.Sum(o => o.PlannedHours);
            var actualHours = operations.Sum(o => o.ActualHours ?? 0);
            var stock = await _stockService.GetStockAsync(brigade.Id, cancellationToken);

            result.Add(new BrigadeListItemDto
            {
                BrigadeId = brigade.Id,
                Name = brigade.Name,
                OperationGroupName = brigade.OperationGroup?.Name,
                Headcount = brigade.Headcount,
                OperationsCount = operations.Count,
                CompletedCount = operations.Count(o => o.Status == PlannedOperationStatus.Completed),
                InProgressCount = operations.Count(o => o.Status == PlannedOperationStatus.InProgress),
                PendingCount = operations.Count(o => o.Status == PlannedOperationStatus.Pending),
                OverdueCount = operations.Count(o =>
                    o.Status != PlannedOperationStatus.Completed
                    && o.Status != PlannedOperationStatus.Skipped
                    && o.ProductionPlanItem.ShipmentDate.HasValue
                    && o.ProductionPlanItem.ShipmentDate.Value.ToDateTime(TimeOnly.MinValue) < today),
                PlannedHours = plannedHours,
                ActualHours = actualHours,
                FundHours = fundMinutes / 60m,
                LoadPercent = fundMinutes > 0 ? plannedHours * 60m / fundMinutes * 100m : 0,
                StockPositions = stock.Count,
                StockQuantity = stock.Sum(s => s.Quantity)
            });
        }

        return result;
    }

    public async Task<BrigadePlanDto> GetBrigadePlanAsync(
        int brigadeId,
        DateTime periodStart,
        DateTime periodEnd,
        bool includeCompleted,
        CancellationToken cancellationToken)
    {
        var brigade = await _brigadeRepository.GetByIdAsync(brigadeId, cancellationToken)
            ?? throw new KeyNotFoundException($"Бригада с ID {brigadeId} не найдена");

        var plans = await _planRepository.GetAllAsync(cancellationToken);
        var relevantPlans = FilterPlans(plans, periodStart, periodEnd);

        var routeCache = new Dictionary<int, List<PlannedOperation>>();

        var allOperations = new List<(ProductionPlan Plan, ProductionPlanItem Item, PlannedOperation Operation)>();
        var operations = new List<(ProductionPlan Plan, ProductionPlanItem Item, PlannedOperation Operation)>();

        foreach (var plan in relevantPlans)
        {
            foreach (var item in plan.Items)
            {
                foreach (var operation in item.PlannedOperations)
                {
                    if (operation.BrigadeId != brigadeId)
                        continue;

                    allOperations.Add((plan, item, operation));

                    if (!includeCompleted
                        && (operation.Status == PlannedOperationStatus.Completed
                            || operation.Status == PlannedOperationStatus.Skipped))
                    {
                        continue;
                    }

                    operations.Add((plan, item, operation));
                }
            }
        }

        var stock = await _stockService.GetStockAsync(brigadeId, cancellationToken);
        var semiStockByPart = stock
            .Where(s => s.KindCode == (int)BrigadeStockKind.SemiFinished)
            .GroupBy(s => s.PartId)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));

        var finishedStockByPart = stock
            .Where(s => s.KindCode == (int)BrigadeStockKind.Finished)
            .GroupBy(s => s.PartId)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));

        var audits = await _auditRepository.GetByOperationIdsAsync(
            operations.Select(o => o.Operation.Id).ToList(), cancellationToken);
        var auditsByOperation = audits
            .GroupBy(a => a.PlannedOperationId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // Чисто сдано на склад ГП по каждой операции (для формы возврата).
        var handoverTotals = await _transferRepository.GetHandoverTotalsAsync(
            operations.Select(o => o.Operation.Id).ToList(), cancellationToken);

        var operationDtos = operations
            .Select(entry =>
            {
                var (plan, item, operation) = entry;

                if (!routeCache.TryGetValue(item.Id, out var route))
                {
                    route = GetRoute(item);
                    routeCache[item.Id] = route;
                }

                var index = route.FindIndex(o => o.Id == operation.Id);
                var next = index >= 0 && index < route.Count - 1 ? route[index + 1] : null;
                var isFirst = index <= 0;
                var isFinal = index == route.Count - 1;
                var semiQuantity = semiStockByPart.TryGetValue(item.PartId, out var semi)
                    ? semi
                    : 0;
                var finishedQuantity = finishedStockByPart.TryGetValue(item.PartId, out var finished)
                    ? finished
                    : 0;

                return new BrigadeOperationDto
                {
                    PlannedOperationId = operation.Id,
                    PlanId = plan.Id,
                    PlanItemId = item.Id,
                    PartId = item.PartId,
                    PartName = item.Part?.Name ?? $"Деталь #{item.PartId}",
                    ChapterName = item.Part?.Chapter?.Name ?? string.Empty,
                    ComplectationNumber = item.Complectation?.Number,
                    ShipmentDate = item.ShipmentDate,
                    Priority = item.Priority,
                    OperationTypeId = operation.PartOperation?.OperationTypeId ?? 0,
                    OperationTypeCode = operation.PartOperation?.OperationType?.Code ?? string.Empty,
                    OperationTypeName = operation.PartOperation?.OperationType?.Name ?? string.Empty,
                    SequenceNumber = operation.PartOperation?.SequenceNumber ?? 0,
                    BrigadeId = operation.BrigadeId,
                    BrigadeName = operation.Brigade?.Name ?? brigade.Name,
                    PlannedQuantity = operation.PlannedQuantity,
                    PlannedHours = operation.PlannedHours,
                    ActualQuantity = operation.ActualQuantity ?? 0,
                    ActualHours = operation.ActualHours ?? 0,
                    RemainingQuantity = Math.Max(
                        0, operation.PlannedQuantity - (operation.ActualQuantity ?? 0)),
                    AvailableInput = isFirst ? 0 : semiQuantity,
                    StockQuantity = isFinal ? finishedQuantity : semiQuantity,
                    HandedOverQuantity = handoverTotals.TryGetValue(operation.Id, out var handed)
                        ? handed
                        : 0,
                    IsFirstOperation = isFirst,
                    IsFinalOperation = isFinal,
                    NextBrigadeName = next?.Brigade?.Name,
                    Status = operation.Status.ToString(),
                    StatusCode = (int)operation.Status,
                    ProgressEntries = operation.ProgressEntries
                        .OrderByDescending(e => e.EntryDate)
                        .ThenByDescending(e => e.Id)
                        .Select(e => new BrigadeProgressEntryDto
                        {
                            Id = e.Id,
                            EntryDate = e.EntryDate,
                            Quantity = e.Quantity,
                            Hours = e.Hours,
                            Notes = e.Notes,
                            UserId = e.UserId,
                            CreatedAt = e.CreatedAt
                        })
                        .ToList(),
                    Audit = (auditsByOperation.TryGetValue(operation.Id, out var opAudits)
                            ? opAudits
                            : new List<OperationProgressAudit>())
                        .Select(a => new ProgressAuditDto
                        {
                            Id = a.Id,
                            EntryId = a.OperationProgressEntryId,
                            Action = AuditActionName(a.Action),
                            ActionCode = (int)a.Action,
                            EntryDate = a.EntryDate,
                            OldQuantity = a.OldQuantity,
                            NewQuantity = a.NewQuantity,
                            OldHours = a.OldHours,
                            NewHours = a.NewHours,
                            UserId = a.UserId,
                            ChangedAt = a.ChangedAt,
                            Reason = a.Reason
                        })
                        .ToList()
                };
            })
            .OrderBy(o => o.Priority)
            .ThenBy(o => o.ShipmentDate.HasValue ? 0 : 1)
            .ThenBy(o => o.ShipmentDate)
            .ThenBy(o => o.ComplectationNumber)
            .ThenBy(o => o.PartName)
            .ThenBy(o => o.SequenceNumber)
            .ToList();

        var workingDays = CountWorkingDays(periodStart, periodEnd, brigade.WorkingDaysPerWeek);
        var fundMinutes = brigade.ShiftMinutes
                          * brigade.ShiftsPerDay
                          * workingDays
                          * Math.Max(1, brigade.Headcount);

        var plannedHours = allOperations
            .Where(o => o.Operation.Status != PlannedOperationStatus.Skipped)
            .Sum(o => o.Operation.PlannedHours);
        var actualHours = allOperations.Sum(o => o.Operation.ActualHours ?? 0);

        var transfers = await _transferRepository.GetByBrigadeAsync(
            brigadeId, periodStart, periodEnd, cancellationToken);

        return new BrigadePlanDto
        {
            BrigadeId = brigade.Id,
            BrigadeName = brigade.Name,
            OperationGroupName = brigade.OperationGroup?.Name,
            Headcount = brigade.Headcount,
            ShiftMinutes = brigade.ShiftMinutes,
            ShiftsPerDay = brigade.ShiftsPerDay,
            WorkingDaysPerWeek = brigade.WorkingDaysPerWeek,
            PeriodStart = periodStart.Date,
            PeriodEnd = periodEnd.Date,
            WorkingDays = workingDays,
            FundMinutes = fundMinutes,
            PlannedHours = plannedHours,
            ActualHours = actualHours,
            PlanLoadPercent = fundMinutes > 0 ? plannedHours * 60m / fundMinutes * 100m : 0,
            Operations = operationDtos,
            Stock = stock,
            Transfers = transfers.Select(t => new BrigadeTransferDto
            {
                Id = t.Id,
                TransferDate = t.TransferDate,
                PartId = t.PartId,
                PartName = t.Part?.Name ?? $"Деталь #{t.PartId}",
                Quantity = t.Quantity,
                Kind = TransferKindName(t.Kind),
                KindCode = (int)t.Kind,
                FromWarehouseName = t.FromBrigadeWarehouse?.Name,
                ToWarehouseName = t.ToBrigadeWarehouse?.Name ?? "Склад готовой продукции",
                UserId = t.UserId,
                Notes = t.Notes,
                IsReversed = t.IsReversed
            }).ToList()
        };
    }

    private static List<ProductionPlan> FilterPlans(
        IEnumerable<ProductionPlan> plans,
        DateTime periodStart,
        DateTime periodEnd)
    {
        var from = periodStart.Date;
        var to = periodEnd.Date;

        return plans
            .Where(p => p.PeriodStart.Date <= to && p.PeriodEnd.Date >= from)
            .ToList();
    }

    private static List<PlannedOperation> GetRoute(ProductionPlanItem item)
    {
        return item.PlannedOperations
            .Where(o => o.Status != PlannedOperationStatus.Skipped)
            .OrderBy(o => o.PartOperation?.SequenceNumber ?? int.MaxValue)
            .ThenBy(o => o.Id)
            .ToList();
    }

    private static string TransferKindName(BrigadeTransferKind kind) => kind switch
    {
        BrigadeTransferKind.ProductionOutput => "Выпуск на склад бригады",
        BrigadeTransferKind.ToNextBrigade => "Передача следующему переделу",
        BrigadeTransferKind.ToFinishedGoods => "Сдача на склад ГП",
        BrigadeTransferKind.ReturnFromFinishedGoods => "Возврат со склада ГП",
        _ => kind.ToString()
    };

    private static string AuditActionName(ProgressAuditAction action) => action switch
    {
        ProgressAuditAction.Created => "Добавление",
        ProgressAuditAction.Updated => "Изменение",
        ProgressAuditAction.Deleted => "Удаление",
        _ => action.ToString()
    };

    private static int CountWorkingDays(DateTime start, DateTime end, int workingDaysPerWeek)
    {
        if (workingDaysPerWeek >= 7)
            return Math.Max(0, (end.Date - start.Date).Days + 1);

        var allowed = Math.Clamp(workingDaysPerWeek, 1, 6);
        var count = 0;

        for (var date = start.Date; date <= end.Date; date = date.AddDays(1))
        {
            var index = date.DayOfWeek == DayOfWeek.Sunday ? 6 : (int)date.DayOfWeek - 1;
            if (index < allowed)
                count++;
        }

        return count;
    }
}
