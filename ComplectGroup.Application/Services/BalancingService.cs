using System.Globalization;
using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Domain.Entities.Planning;
using Microsoft.Extensions.Logging;

namespace ComplectGroup.Application.Services;

/// <summary>
/// Расчёт формы ручной балансировки производства и создание плана.
/// </summary>
public class BalancingService : IBalancingService
{
    private const string NoGroupName = "Без передела";

    /// <summary>Идентификатор виртуальной группы в режиме «по бригадам».</summary>
    private const int BalancingByBrigadeGroupId = -1;

    /// <summary>Название виртуальной группы в режиме «по бригадам».</summary>
    private const string BrigadesGroupName = "Бригады (переделы)";

    private readonly IComplectationRepository _complectationRepository;
    private readonly IShippingTransactionRepository _shippingRepository;
    private readonly IWarehouseItemRepository _warehouseRepository;
    private readonly IPartOperationRepository _partOperationRepository;
    private readonly IAssemblyRepository _assemblyRepository;
    private readonly IProductionPlanRepository _planRepository;
    private readonly IOperationGroupRepository _operationGroupRepository;
    private readonly IBrigadeRepository _brigadeRepository;
    private readonly ILogger<BalancingService> _logger;

    public BalancingService(
        IComplectationRepository complectationRepository,
        IShippingTransactionRepository shippingRepository,
        IWarehouseItemRepository warehouseRepository,
        IPartOperationRepository partOperationRepository,
        IAssemblyRepository assemblyRepository,
        IProductionPlanRepository planRepository,
        IOperationGroupRepository operationGroupRepository,
        IBrigadeRepository brigadeRepository,
        ILogger<BalancingService> logger)
    {
        _complectationRepository = complectationRepository;
        _shippingRepository = shippingRepository;
        _warehouseRepository = warehouseRepository;
        _partOperationRepository = partOperationRepository;
        _assemblyRepository = assemblyRepository;
        _planRepository = planRepository;
        _operationGroupRepository = operationGroupRepository;
        _brigadeRepository = brigadeRepository;
        _logger = logger;
    }

    public async Task<BalanceResultDto> BuildAsync(BalanceFilterDto filter, CancellationToken cancellationToken)
    {
        var periodStart = filter.PlanPeriodStart == default ? DateTime.Today : filter.PlanPeriodStart.Date;
        var periodEnd = filter.PlanPeriodEnd == default ? periodStart.AddDays(6) : filter.PlanPeriodEnd.Date;
        if (periodStart > periodEnd)
            (periodStart, periodEnd) = (periodEnd, periodStart);

        var allComplectations = await _complectationRepository.GetAllAsync(cancellationToken);

        // 1. Комплектации, участвующие в балансировке.
        var candidates = allComplectations
            .Where(c => c.Status != ComplectationStatus.FullyShipped && !c.IsIgnored)
            .Where(c => !filter.ShippingFrom.HasValue || c.ShippingDate >= filter.ShippingFrom.Value)
            .Where(c => !filter.ShippingTo.HasValue || c.ShippingDate <= filter.ShippingTo.Value)
            .ToList();

        var compleсtationOptions = candidates
            .OrderBy(c => c.ShippingDate)
            .ThenBy(c => c.Number, NaturalStringComparer.Instance)
            .Select(c => new BalanceComplectationOptionDto
            {
                Id = c.Id,
                Number = c.Number,
                ShippingDate = c.ShippingDate,
                Customer = c.Customer
            })
            .ToList();

        if (filter.ComplectationIds.Count > 0)
        {
            var selected = filter.ComplectationIds.ToHashSet();
            candidates = candidates.Where(c => selected.Contains(c.Id)).ToList();
        }

        // 2. Отгруженные количества по позициям.
        var positionIds = candidates
            .SelectMany(c => c.Positions)
            .Select(p => p.Id)
            .Distinct()
            .ToList();

        var shippedByPosition = await _shippingRepository
            .GetShippedQuantitiesByPositionIdsAsync(positionIds, cancellationToken);

        // 3. Агрегируем строки «комплектация + деталь».
        var rawRows = new List<RawRow>();
        foreach (var complectation in candidates)
        {
            var grouped = new Dictionary<int, RawRow>();

            foreach (var position in complectation.Positions)
            {
                var shipped = shippedByPosition.TryGetValue(position.Id, out var s) ? s : 0;
                var remaining = Math.Max(0, position.Quantity - shipped);
                if (remaining == 0)
                    continue;

                if (!grouped.TryGetValue(position.PartId, out var row))
                {
                    row = new RawRow
                    {
                        ComplectationId = complectation.Id,
                        ComplectationNumber = complectation.Number,
                        ShippingDate = complectation.ShippingDate,
                        PartId = position.PartId,
                        PartName = position.Part?.Name ?? $"Деталь #{position.PartId}",
                        ChapterId = position.Part?.Chapter?.Id ?? 0,
                        ChapterName = position.Part?.Chapter?.Name ?? string.Empty,
                        PartIsPurchased = position.Part?.IsPurchased ?? false
                    };
                    grouped[position.PartId] = row;
                }

                row.RemainingQuantity += remaining;
                row.ShippedQuantity += shipped;
                row.SourcePositionIds.Add(position.Id);
            }

            rawRows.AddRange(grouped.Values);
        }

        // 4. Фильтр по разделам.
        if (filter.ChapterIds.Count > 0)
        {
            var chapterFilter = filter.ChapterIds.ToHashSet();
            rawRows = rawRows.Where(r => chapterFilter.Contains(r.ChapterId)).ToList();
        }

        // 4a. Скрыть ПКИ: сам деталь-ПКИ или деталь внутри сборки-ПКИ.
        if (filter.HidePurchased && rawRows.Count > 0)
        {
            var purchasedFromAssemblies = await GetPurchasedSubtreePartIdsAsync(cancellationToken);
            rawRows = rawRows
                .Where(r => !(r.PartIsPurchased || purchasedFromAssemblies.Contains(r.PartId)))
                .ToList();
        }

        // 5. Склад и распределение дефицита по строкам.
        var warehouseItems = await _warehouseRepository.GetAllAsync(cancellationToken);
        var warehouseByPart = warehouseItems
            .GroupBy(w => w.PartId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.AvailableQuantity));

        var demandByPart = rawRows
            .GroupBy(r => r.PartId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.RemainingQuantity));

        var deficitByPart = demandByPart.ToDictionary(
            kv => kv.Key,
            kv => Math.Max(0, kv.Value - (warehouseByPart.TryGetValue(kv.Key, out var wh) ? wh : 0)));

        foreach (var partGroup in rawRows
                     .GroupBy(r => r.PartId)
                     .OrderBy(g => g.Key))
        {
            var stockLeft = warehouseByPart.TryGetValue(partGroup.Key, out var wh) ? wh : 0;

            foreach (var row in partGroup
                         .OrderBy(r => r.ShippingDate)
                         .ThenBy(r => r.ComplectationNumber, NaturalStringComparer.Instance)
                         .ThenBy(r => r.PartName))
            {
                var covered = Math.Min(row.RemainingQuantity, Math.Max(0, stockLeft));
                stockLeft -= covered;
                row.RowDeficit = row.RemainingQuantity - covered;
            }
        }

        // 6. Нормы по операциям.
        var partIds = rawRows.Select(r => r.PartId).Distinct().ToList();
        var operations = await _partOperationRepository.GetActiveByPartIdsAsync(partIds, cancellationToken);

        var operationsByPart = operations
            .GroupBy(o => o.PartId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // Колонки: передел + бригада. В режиме «по бригадам» ключ не зависит
        // от группы — трудоёмкость всех операций бригады суммируется.
        var columnKeys = new Dictionary<(int GroupId, int BrigadeId), (string GroupName, string BrigadeName, int BrigadeId)>();
        var normByPartColumn = new Dictionary<int, Dictionary<(int GroupId, int BrigadeId), decimal>>();

        foreach (var partId in partIds)
        {
            var partNorm = new Dictionary<(int, int), decimal>();

            if (!operationsByPart.TryGetValue(partId, out var partOperations))
            {
                normByPartColumn[partId] = partNorm;
                continue;
            }

            foreach (var op in partOperations)
            {
                var groupId = filter.ByBrigade ? BalancingByBrigadeGroupId : ResolveGroupId(op);
                var groupName = filter.ByBrigade
                    ? BrigadesGroupName
                    : (op.OperationType?.OperationGroup?.Name
                        ?? op.Brigade?.OperationGroup?.Name
                        ?? (groupId == 0 ? NoGroupName : $"Передел #{groupId}"));
                var brigadeName = op.Brigade?.Name ?? $"Бригада #{op.BrigadeId}";
                var key = (groupId, op.BrigadeId);

                if (!columnKeys.ContainsKey(key))
                    columnKeys[key] = (groupName, brigadeName, op.BrigadeId);

                partNorm[key] = partNorm.TryGetValue(key, out var existing)
                    ? existing + op.PlannedLaborHours
                    : op.PlannedLaborHours;
            }

            normByPartColumn[partId] = partNorm;
        }

        // 7. Настройки бригад и фонд времени.
        var brigades = await GetBrigadesAsync(cancellationToken);
        var brigadeById = brigades.ToDictionary(b => b.Id);

        // Сортировка колонок-бригад: сначала номер бригады (свой), затем —
        // номер передела её группы операций. Всё без номера — в начале (по Id).
        var groupSortOrders = (await _operationGroupRepository.GetAllAsync(cancellationToken))
            .ToDictionary(g => g.Id, g => g.SortOrder);

        int? GroupSortOrder(Brigade brigade)
        {
            if (brigade.OperationGroupId.HasValue &&
                groupSortOrders.TryGetValue(brigade.OperationGroupId.Value, out var sortOrder))
                return sortOrder;

            return null;
        }

        var workingDays = CountWorkingDays(periodStart, periodEnd, 5);

        var groups = new List<BalanceGroupDto>();

        if (filter.ByBrigade)
        {
            // Режим «по переделам»: колонка на каждую бригаду справочника,
            // в том числе без операций в выбранных строках — все переделы видны сразу.
            // Порядок: бригады без своего номера — в начале (по Id, внутри — по номеру
            // передела группы), затем бригады по своему номеру.
            var groupDto = new BalanceGroupDto
            {
                OperationGroupId = BalancingByBrigadeGroupId,
                OperationGroupName = BrigadesGroupName
            };

            foreach (var brigade in brigades
                         .OrderBy(b => b.SortOrder.HasValue ? 1 : 0)
                         .ThenBy(b => b.SortOrder ?? 0)
                         .ThenBy(b => GroupSortOrder(b).HasValue ? 1 : 0)
                         .ThenBy(b => GroupSortOrder(b) ?? 0)
                         .ThenBy(b => b.Id))
            {
                var columnDto = new BalanceColumnDto
                {
                    OperationGroupId = BalancingByBrigadeGroupId,
                    OperationGroupName = groupDto.OperationGroupName,
                    BrigadeId = brigade.Id,
                    BrigadeName = brigade.Name,
                    Headcount = brigade.Headcount,
                    ShiftMinutes = brigade.ShiftMinutes,
                    ShiftsPerDay = brigade.ShiftsPerDay,
                    WorkingDaysPerWeek = brigade.WorkingDaysPerWeek
                };

                var brigadeWorkingDays = CountWorkingDays(
                    periodStart, periodEnd, columnDto.WorkingDaysPerWeek);

                columnDto.FundMinutes = columnDto.ShiftMinutes
                                        * columnDto.ShiftsPerDay
                                        * brigadeWorkingDays
                                        * Math.Max(1, columnDto.Headcount);

                groupDto.Columns.Add(columnDto);
                groupDto.FundMinutes += columnDto.FundMinutes;
            }

            groups.Add(groupDto);
        }
        else
        {
            foreach (var group in columnKeys
                         .GroupBy(kv => kv.Key.GroupId)
                         .OrderBy(g => groupSortOrders.TryGetValue(g.Key, out var so) && so.HasValue ? 1 : 0)
                         .ThenBy(g => groupSortOrders.TryGetValue(g.Key, out var so2) ? so2 ?? 0 : 0)
                         .ThenBy(g => g.Key))
            {
                var groupDto = new BalanceGroupDto
                {
                    OperationGroupId = group.Key,
                    OperationGroupName = group.First().Value.GroupName
                };

                var seenBrigades = new HashSet<int>();

                foreach (var column in group.OrderBy(c => c.Value.BrigadeName, StringComparer.CurrentCulture))
                {
                    var brigadeId = column.Key.BrigadeId;
                    brigadeById.TryGetValue(brigadeId, out var brigade);

                    var columnDto = new BalanceColumnDto
                    {
                        OperationGroupId = group.Key,
                        OperationGroupName = groupDto.OperationGroupName,
                        BrigadeId = brigadeId,
                        BrigadeName = column.Value.BrigadeName,
                        Headcount = brigade?.Headcount ?? 1,
                        ShiftMinutes = brigade?.ShiftMinutes ?? 480,
                        ShiftsPerDay = brigade?.ShiftsPerDay ?? 1,
                        WorkingDaysPerWeek = brigade?.WorkingDaysPerWeek ?? 5
                    };

                    var brigadeWorkingDays = CountWorkingDays(
                        periodStart, periodEnd, columnDto.WorkingDaysPerWeek);

                    columnDto.FundMinutes = columnDto.ShiftMinutes
                                            * columnDto.ShiftsPerDay
                                            * brigadeWorkingDays
                                            * Math.Max(1, columnDto.Headcount);

                    groupDto.Columns.Add(columnDto);

                    if (seenBrigades.Add(brigadeId))
                        groupDto.FundMinutes += columnDto.FundMinutes;
                }

                groups.Add(groupDto);
            }
        }

        // 8. Фильтр видимости переделов — только в режиме «по операциям»;
        //    в режиме «по бригадам» всегда показываются все бригады.
        if (!filter.ByBrigade && filter.OperationGroupIds.Count > 0)
        {
            var groupsFilter = filter.OperationGroupIds.ToHashSet();
            groups = groups.Where(g => groupsFilter.Contains(g.OperationGroupId)).ToList();
        }

        var visibleColumns = groups
            .SelectMany(g => g.Columns)
            .Select(c => (c.OperationGroupId, c.BrigadeId))
            .ToHashSet();

        // 9. Сборочные единицы.
        var assemblyInfo = await BuildAssemblyInfoAsync(partIds, cancellationToken);

        // 10. Уже запланированные количества.
        var selectedComplectationIds = candidates.Select(c => c.Id).ToList();
        var alreadyPlanned = await _planRepository
            .GetActivePlannedQuantitiesAsync(selectedComplectationIds, cancellationToken);

        // 11. Итоговые строки.
        var rows = new List<BalanceRowDto>();
        foreach (var raw in rawRows)
        {
            var partNorm = normByPartColumn.TryGetValue(raw.PartId, out var n)
                ? n
                : new Dictionary<(int, int), decimal>();

            var row = new BalanceRowDto
            {
                ComplectationId = raw.ComplectationId,
                ComplectationNumber = raw.ComplectationNumber,
                ShippingDate = raw.ShippingDate,
                PartId = raw.PartId,
                PartName = raw.PartName,
                ChapterId = raw.ChapterId,
                ChapterName = raw.ChapterName,
                SourcePositionIds = raw.SourcePositionIds.OrderBy(x => x).ToList(),
                RemainingQuantity = raw.RemainingQuantity,
                ShippedQuantity = raw.ShippedQuantity,
                TotalDemand = demandByPart.TryGetValue(raw.PartId, out var demand) ? demand : raw.RemainingQuantity,
                WarehouseQuantity = warehouseByPart.TryGetValue(raw.PartId, out var wh) ? wh : 0,
                TotalDeficit = deficitByPart.TryGetValue(raw.PartId, out var def) ? def : 0,
                RowDeficit = raw.RowDeficit,
                AlreadyPlannedQuantity = alreadyPlanned.TryGetValue((raw.ComplectationId, raw.PartId), out var ap) ? ap : 0,
                TotalNormHours = partNorm.Values.Sum(),
                AssemblyName = assemblyInfo.NameByPart.TryGetValue(raw.PartId, out var an) ? an : null,
                AssemblyPath = assemblyInfo.PathByPart.TryGetValue(raw.PartId, out var apath) ? apath : null
            };

            foreach (var (key, norm) in partNorm)
            {
                if (!visibleColumns.Contains(key))
                    continue;

                row.NormHoursByColumn[$"{key.Item1}:{key.Item2}"] = norm;
                row.Norms.Add(new BalanceNormDto
                {
                    OperationGroupId = key.Item1,
                    OperationGroupName = columnKeys.TryGetValue(key, out var meta) ? meta.GroupName : string.Empty,
                    BrigadeId = key.Item2,
                    BrigadeName = columnKeys.TryGetValue(key, out var meta2) ? meta2.BrigadeName : string.Empty,
                    NormHours = norm
                });
            }

            rows.Add(row);
        }

        if (filter.OnlyDeficit)
            rows = rows.Where(r => r.RowDeficit > 0).ToList();

        rows = rows
            .OrderBy(r => r.ShippingDate)
            .ThenBy(r => r.ComplectationNumber, NaturalStringComparer.Instance)
            .ThenBy(r => r.PartName, StringComparer.CurrentCulture)
            .ToList();

        // 12. Опции фильтров.
        var chapters = candidates
            .SelectMany(c => c.Positions)
            .GroupBy(p => p.Part?.Chapter?.Id ?? 0)
            .Where(g => g.Key != 0)
            .Select(g => new BalanceOptionDto
            {
                Id = g.Key,
                Name = g.First().Part?.Chapter?.Name ?? $"Раздел #{g.Key}"
            })
            .OrderBy(o => o.Name, StringComparer.CurrentCulture)
            .ToList();

        var operationGroups = await _operationGroupRepository.GetAllAsync(cancellationToken);
        var groupOptions = operationGroups
            .Select(g => new BalanceOptionDto { Id = g.Id, Name = g.Name })
            .OrderBy(o => o.Name, StringComparer.CurrentCulture)
            .ToList();

        if (groups.Any(g => g.OperationGroupId == 0))
            groupOptions.Add(new BalanceOptionDto { Id = 0, Name = NoGroupName });

        var overlapping = await _planRepository.HasOverlappingActivePlanAsync(
            periodStart, periodEnd.AddDays(1), null, false, cancellationToken);

        return new BalanceResultDto
        {
            PlanPeriodStart = periodStart,
            PlanPeriodEnd = periodEnd,
            Rows = rows,
            Groups = groups,
            Complectations = compleсtationOptions,
            Chapters = chapters,
            OperationGroups = groupOptions,
            TotalFundMinutes = groups.SelectMany(g => g.Columns).Sum(c => c.FundMinutes),
            WorkingDays = workingDays,
            HasOverlappingPlan = overlapping
        };
    }

    public async Task<int> CreatePlanAsync(BalanceSaveRequest request, CancellationToken cancellationToken)
    {
        var periodStart = request.PlanPeriodStart == default ? DateTime.Today : request.PlanPeriodStart.Date;
        var periodEnd = request.PlanPeriodEnd == default ? periodStart.AddDays(6) : request.PlanPeriodEnd.Date;

        if (periodStart > periodEnd)
            throw new ArgumentException("Дата начала периода не может быть позже даты окончания");

        // Объединяем строки по комплектации и детали.
        var merged = new Dictionary<(int ComplectationId, int PartId), BalanceSaveRowDto>();
        foreach (var row in request.Rows)
        {
            if (row.Quantity <= 0 || row.ComplectationId <= 0 || row.PartId <= 0)
                continue;

            var key = (row.ComplectationId, row.PartId);
            if (merged.TryGetValue(key, out var existing))
            {
                existing.Quantity += row.Quantity;
                existing.SourcePositionId = null;
            }
            else
            {
                merged[key] = new BalanceSaveRowDto
                {
                    ComplectationId = row.ComplectationId,
                    PartId = row.PartId,
                    Quantity = row.Quantity,
                    SourcePositionId = row.SourcePositionId,
                    ShipmentDate = row.ShipmentDate
                };
            }
        }

        if (merged.Count == 0)
            throw new ArgumentException("Не выбрано ни одной позиции для плана");

        if (await _planRepository.HasOverlappingActivePlanAsync(
                periodStart, periodEnd.AddDays(1), null, request.AllowOverlap, cancellationToken))
            throw new InvalidOperationException("Период пересекается с другим активным планом");

        // Проверяем, что комплектации существуют.
        var complectationIds = merged.Keys.Select(k => k.ComplectationId).Distinct().ToList();
        var complectations = await _complectationRepository.GetAllAsync(cancellationToken);
        var complectationById = complectations
            .Where(c => complectationIds.Contains(c.Id))
            .ToDictionary(c => c.Id);

        var missing = complectationIds.Where(id => !complectationById.ContainsKey(id)).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException($"Не найдены комплектации: {string.Join(", ", missing)}");

        var partIds = merged.Keys.Select(k => k.PartId).Distinct().ToList();
        var operations = await _partOperationRepository.GetActiveByPartIdsAsync(partIds, cancellationToken);
        var operationsByPart = operations
            .GroupBy(o => o.PartId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var plan = new ProductionPlan
        {
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            Status = ProductionPlanStatus.Draft,
            Kind = ProductionPlanKind.Balanced
        };

        foreach (var ((complectationId, partId), row) in merged)
        {
            var complectation = complectationById[complectationId];

            var item = new ProductionPlanItem
            {
                PartId = partId,
                Quantity = row.Quantity,
                ComplectationId = complectationId,
                SourcePositionId = row.SourcePositionId,
                ShipmentDate = row.ShipmentDate ?? complectation.ShippingDate
            };

            if (operationsByPart.TryGetValue(partId, out var partOperations))
            {
                foreach (var op in partOperations)
                {
                    item.PlannedOperations.Add(new PlannedOperation
                    {
                        PartOperationId = op.Id,
                        BrigadeId = op.BrigadeId,
                        PlannedQuantity = row.Quantity,
                        PlannedHours = row.Quantity * op.PlannedLaborHours,
                        Status = PlannedOperationStatus.Pending
                    });
                }
            }

            plan.AddItem(item);
        }

        await _planRepository.AddAsync(plan, cancellationToken);

        _logger.LogInformation(
            "Создан план балансировки {PlanId}: период {Start}–{End}, позиций {Count}, без маршрута {NoRoute}",
            plan.Id,
            periodStart,
            periodEnd,
            merged.Count,
            merged.Keys.Count(k => !operationsByPart.ContainsKey(k.PartId)));

        return plan.Id;
    }

    private static int ResolveGroupId(PartOperation operation)
    {
        var groupId = operation.OperationType?.OperationGroupId;
        if (groupId.HasValue && groupId.Value > 0)
            return groupId.Value;

        var brigadeGroupId = operation.Brigade?.OperationGroupId;
        if (brigadeGroupId.HasValue && brigadeGroupId.Value > 0)
            return brigadeGroupId.Value;

        return 0;
    }

    private async Task<List<Brigade>> GetBrigadesAsync(CancellationToken cancellationToken)
    {
        return await _brigadeRepository.GetAllAsync(cancellationToken);
    }

    private static int CountWorkingDays(DateTime start, DateTime end)
        => CountWorkingDays(start, end, 7);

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

    private async Task<AssemblyInfo> BuildAssemblyInfoAsync(
        IReadOnlyCollection<int> partIds,
        CancellationToken cancellationToken)
    {
        var result = new AssemblyInfo();
        if (partIds.Count == 0)
            return result;

        var assemblies = await _assemblyRepository.GetAllAsync(cancellationToken);
        var assemblyById = assemblies.ToDictionary(a => a.Id);

        // Деталь -> сборки, в которые она входит напрямую.
        var parentsByPart = new Dictionary<int, List<Assembly>>();
        // Сборка -> сборки, в которые она входит напрямую.
        var parentsByAssembly = new Dictionary<int, List<Assembly>>();

        foreach (var assembly in assemblies)
        {
            foreach (var component in assembly.Components)
            {
                if (component.PartId.HasValue)
                {
                    if (!parentsByPart.TryGetValue(component.PartId.Value, out var list))
                    {
                        list = new List<Assembly>();
                        parentsByPart[component.PartId.Value] = list;
                    }

                    if (list.All(a => a.Id != assembly.Id))
                        list.Add(assembly);
                }

                if (component.ComponentAssemblyId.HasValue)
                {
                    if (!parentsByAssembly.TryGetValue(component.ComponentAssemblyId.Value, out var list))
                    {
                        list = new List<Assembly>();
                        parentsByAssembly[component.ComponentAssemblyId.Value] = list;
                    }

                    if (list.All(a => a.Id != assembly.Id))
                        list.Add(assembly);
                }
            }
        }

        foreach (var partId in partIds)
        {
            if (!parentsByPart.TryGetValue(partId, out var directParents) || directParents.Count == 0)
                continue;

            var names = directParents
                .Select(a => a.Name)
                .OrderBy(n => n, StringComparer.CurrentCulture)
                .ToList();

            result.NameByPart[partId] = string.Join(", ", names);

            var paths = new List<string>();
            foreach (var parent in directParents.OrderBy(a => a.Name, StringComparer.CurrentCulture))
            {
                var chain = new List<string> { parent.Name };
                var visited = new HashSet<int> { parent.Id };
                var current = parent;

                while (parentsByAssembly.TryGetValue(current.Id, out var grandparents)
                       && grandparents.Count > 0)
                {
                    var next = grandparents
                        .Where(a => !visited.Contains(a.Id))
                        .OrderBy(a => a.Name, StringComparer.CurrentCulture)
                        .FirstOrDefault();

                    if (next == null)
                        break;

                    chain.Add(next.Name);
                    visited.Add(next.Id);
                    current = next;
                }

                paths.Add(string.Join(" → ", chain));
            }

            result.PathByPart[partId] = string.Join("; ", paths);
        }

        return result;
    }

    private sealed class RawRow
    {
        public int ComplectationId { get; set; }
        public string ComplectationNumber { get; set; } = string.Empty;
        public DateOnly ShippingDate { get; set; }
        public int PartId { get; set; }
        public string PartName { get; set; } = string.Empty;
        public int ChapterId { get; set; }
        public string ChapterName { get; set; } = string.Empty;
        public int RemainingQuantity { get; set; }
        public int ShippedQuantity { get; set; }
        public int RowDeficit { get; set; }

        /// <summary>Признак ПКИ у самой детали.</summary>
        public bool PartIsPurchased { get; set; }

        public List<int> SourcePositionIds { get; set; } = new();
    }

    private sealed class AssemblyInfo
    {
        public Dictionary<int, string> NameByPart { get; } = new();
        public Dictionary<int, string> PathByPart { get; } = new();
    }

    /// <summary>
    /// Части, входящие в сборки-ПКИ (напрямую или через вложенные сборки).
    /// </summary>
    private async Task<HashSet<int>> GetPurchasedSubtreePartIdsAsync(CancellationToken cancellationToken)
    {
        var result = new HashSet<int>();

        var assemblies = await _assemblyRepository.GetAllAsync(cancellationToken);
        var componentsByAssembly = assemblies
            .Where(a => a.IsPurchased)
            .GroupBy(a => a.Id)
            .ToDictionary(g => g.Key, g => g.SelectMany(a => a.Components).ToList());

        var assemblyById = assemblies.ToDictionary(a => a.Id);

        // Спускаемся вниз по дереву от каждой сборки-ПКИ:
        // все детали и вложенные сборки покупаются вместе с ней.
        var queue = new Queue<int>(componentsByAssembly.Keys);
        var visited = new HashSet<int>(queue);

        while (queue.Count > 0)
        {
            var assemblyId = queue.Dequeue();
            if (!componentsByAssembly.TryGetValue(assemblyId, out var components))
                continue;

            foreach (var component in components)
            {
                if (component.PartId.HasValue)
                {
                    result.Add(component.PartId.Value);
                    continue;
                }

                if (component.ComponentAssemblyId.HasValue &&
                    assemblyById.ContainsKey(component.ComponentAssemblyId.Value) &&
                    visited.Add(component.ComponentAssemblyId.Value))
                {
                    var childId = component.ComponentAssemblyId.Value;
                    queue.Enqueue(childId);
                    // Вложенная сборка покупается целиком — её состав тоже.
                    if (assemblyById.TryGetValue(childId, out var child) && !componentsByAssembly.ContainsKey(childId))
                        componentsByAssembly[childId] = child.Components.ToList();
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Естественная сортировка номеров комплектаций («2» &lt; «10»).
    /// </summary>
    private sealed class NaturalStringComparer : IComparer<string>
    {
        public static readonly NaturalStringComparer Instance = new();

        public int Compare(string? x, string? y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return -1;
            if (y == null) return 1;

            var ix = 0;
            var iy = 0;

            while (ix < x.Length && iy < y.Length)
            {
                if (char.IsDigit(x[ix]) && char.IsDigit(y[iy]))
                {
                    var nx = 0L;
                    while (ix < x.Length && char.IsDigit(x[ix]))
                    {
                        nx = nx * 10 + (x[ix] - '0');
                        ix++;
                    }

                    var ny = 0L;
                    while (iy < y.Length && char.IsDigit(y[iy]))
                    {
                        ny = ny * 10 + (y[iy] - '0');
                        iy++;
                    }

                    if (nx != ny) return nx.CompareTo(ny);
                }
                else
                {
                    var cmp = x[ix].ToString().CompareTo(y[iy].ToString());
                    if (cmp != 0) return cmp;
                    ix++;
                    iy++;
                }
            }

            return (x.Length - ix).CompareTo(y.Length - iy);
        }
    }
}
