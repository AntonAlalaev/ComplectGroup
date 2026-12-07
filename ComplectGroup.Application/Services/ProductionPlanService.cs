using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Domain.Entities.Planning;
using Microsoft.Extensions.Logging;

namespace ComplectGroup.Application.Services;

public class ProductionPlanService : IProductionPlanService
{
    private readonly IProductionPlanRepository _planRepository;
    private readonly IPartRepository _partRepository;
    private readonly IPartOperationRepository _partOperationRepository;
    private readonly IReceiptTransactionRepository _receiptRepository;
    private readonly IWarehouseService _warehouseService;
    private readonly IBrigadeStockService _brigadeStockService;
    private readonly IOperationProgressAuditRepository _auditRepository;
    private readonly IDbTransactionRunner _transactions;
    private readonly ILogger<ProductionPlanService> _logger;

    public ProductionPlanService(
        IProductionPlanRepository planRepository,
        IPartRepository partRepository,
        IPartOperationRepository partOperationRepository,
        IReceiptTransactionRepository receiptRepository,
        IWarehouseService warehouseService,
        IBrigadeStockService brigadeStockService,
        IOperationProgressAuditRepository auditRepository,
        IDbTransactionRunner transactions,
        ILogger<ProductionPlanService> logger)
    {
        _planRepository = planRepository;
        _partRepository = partRepository;
        _partOperationRepository = partOperationRepository;
        _receiptRepository = receiptRepository;
        _warehouseService = warehouseService;
        _brigadeStockService = brigadeStockService;
        _auditRepository = auditRepository;
        _transactions = transactions;
        _logger = logger;
    }

    public async Task<List<ProductionPlanDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var plans = await _planRepository.GetAllAsync(cancellationToken);

        // Сданные количества по парам (план, деталь) — чтобы список и дашборд
        // показывали прогресс сдачи, как карточка отдельного плана.
        var receipts = await _receiptRepository.GetAllAsync(cancellationToken);
        var handedByPlanPart = receipts
            .Where(r => r.ProductionPlanId.HasValue)
            .GroupBy(r => (r.ProductionPlanId!.Value, r.PartId))
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity));

        return plans.Select(p => MapToDto(
            p,
            handedByPlanPart
                .Where(kv => kv.Key.Item1 == p.Id)
                .ToDictionary(kv => kv.Key.Item2, kv => kv.Value)))
            .ToList();
    }

    public async Task<ProductionPlanDto> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {id} не найден");

        var receipts = await _receiptRepository.GetByProductionPlanIdAsync(id, cancellationToken);
        var handedByPart = receipts
            .GroupBy(r => r.PartId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity));

        return MapToDto(plan, handedByPart);
    }

    public async Task<ProductionPlanDto> CreateAsync(
        DateTime periodStart,
        DateTime periodEnd,
        string? notes,
        bool allowOverlap,
        CancellationToken cancellationToken)
    {
        if (periodStart >= periodEnd)
            throw new ArgumentException("Дата начала периода должна быть меньше даты окончания");

        if (await _planRepository.HasOverlappingActivePlanAsync(periodStart, periodEnd, null, allowOverlap, cancellationToken))
            throw new InvalidOperationException("Период пересекается с другим активным планом");

        var plan = new ProductionPlan
        {
            PeriodStart = periodStart.Date,
            PeriodEnd = periodEnd.Date,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = ProductionPlanStatus.Draft
        };

        await _planRepository.AddAsync(plan, cancellationToken);
        _logger.LogInformation("Создан производственный план {Id} на период {Start}–{End}", plan.Id, plan.PeriodStart, plan.PeriodEnd);

        return MapToDto(plan);
    }

    public async Task<ProductionPlanDto> AddItemAsync(
        int planId,
        int partId,
        int quantity,
        int? sourceRequirementId,
        CancellationToken cancellationToken,
        int? complectationId = null,
        DateOnly? shipmentDate = null,
        int priority = 2)
    {
        if (quantity <= 0)
            throw new ArgumentException("Количество должно быть больше 0");

        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        if (plan.Status == ProductionPlanStatus.Closed)
            throw new InvalidOperationException("Нельзя добавить позицию в закрытый план");

        var part = await _partRepository.GetByIdAsync(partId, cancellationToken)
            ?? throw new KeyNotFoundException($"Деталь с ID {partId} не найдена");

        var partOperations = await _partOperationRepository.GetByPartIdAsync(partId, cancellationToken);
        if (partOperations.Count == 0)
            throw new InvalidOperationException("Для детали не задан технологический маршрут");

        var item = new ProductionPlanItem
        {
            PartId = part.Id,
            Quantity = quantity,
            SourceRequirementId = sourceRequirementId,
            ComplectationId = complectationId,
            ShipmentDate = shipmentDate,
            Priority = Math.Clamp(priority, 1, 3)
        };

        foreach (var po in partOperations.Where(o => o.IsActive))
        {
            item.PlannedOperations.Add(new PlannedOperation
            {
                PartOperationId = po.Id,
                BrigadeId = po.BrigadeId,
                PlannedQuantity = quantity,
                PlannedHours = quantity * po.PlannedLaborHours,
                Status = PlannedOperationStatus.Pending
            });
        }

        plan.AddItem(item);
        await _planRepository.UpdateAsync(plan, cancellationToken);

        _logger.LogInformation("В план {PlanId} добавлена деталь {PartId} в количестве {Qty}", planId, partId, quantity);

        var updated = await _planRepository.GetByIdAsync(planId, cancellationToken);
        return MapToDto(updated!);
    }

    public async Task<ProductionPlanDto> ReplaceItemsAsync(
        int planId,
        List<int> partIds,
        List<int> quantities,
        CancellationToken cancellationToken)
    {
        if (partIds.Count != quantities.Count)
            throw new ArgumentException("Списки деталей и количеств не совпадают по размеру");

        // Объединяем дубликаты по детали (суммируем количество)
        var merged = new Dictionary<int, int>();
        for (int i = 0; i < partIds.Count; i++)
        {
            if (quantities[i] <= 0)
                continue;
            if (merged.ContainsKey(partIds[i]))
                merged[partIds[i]] += quantities[i];
            else
                merged[partIds[i]] = quantities[i];
        }

        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        if (plan.Status != ProductionPlanStatus.Draft)
            throw new InvalidOperationException("Изменять позиции можно только в черновике плана");

        // Удаляем существующие позиции
        var existingItemIds = plan.Items.Select(i => i.Id).ToList();
        foreach (var itemId in existingItemIds)
            plan.RemoveItem(itemId);

        // Добавляем новые
        foreach (var (partId, quantity) in merged)
        {
            if (quantity <= 0)
                continue;

            var part = await _partRepository.GetByIdAsync(partId, cancellationToken);
            if (part == null)
                continue;

            var partOperations = await _partOperationRepository.GetByPartIdAsync(partId, cancellationToken);
            if (partOperations.Count == 0)
                continue;

            var item = new ProductionPlanItem
            {
                PartId = part.Id,
                Quantity = quantity,
                SourceRequirementId = null
            };

            foreach (var po in partOperations.Where(o => o.IsActive))
            {
                item.PlannedOperations.Add(new PlannedOperation
                {
                    PartOperationId = po.Id,
                    BrigadeId = po.BrigadeId,
                    PlannedQuantity = quantity,
                    PlannedHours = quantity * po.PlannedLaborHours,
                    Status = PlannedOperationStatus.Pending
                });
            }

            plan.AddItem(item);
        }

        await _planRepository.UpdateAsync(plan, cancellationToken);
        _logger.LogInformation("В план {PlanId} сохранён набор позиций: {Count}", planId, partIds.Count);

        var updated = await _planRepository.GetByIdAsync(planId, cancellationToken);
        return MapToDto(updated!);
    }

    public async Task RemoveItemAsync(int planId, int itemId, CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        plan.RemoveItem(itemId);
        await _planRepository.UpdateAsync(plan, cancellationToken);
    }

    public async Task ApproveAsync(int planId, CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        plan.Approve();
        await _planRepository.UpdateAsync(plan, cancellationToken);
    }

    public async Task StartAsync(int planId, CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        plan.Start();
        await _planRepository.UpdateAsync(plan, cancellationToken);
    }

    public async Task<PlanCloseSummaryDto> CloseAsync(
        int planId,
        bool allowIncomplete,
        CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        if (plan.Status == ProductionPlanStatus.Closed)
            throw new InvalidOperationException("План уже закрыт");

        var receipts = await _receiptRepository.GetByProductionPlanIdAsync(planId, cancellationToken);
        var handedByPart = receipts
            .GroupBy(r => r.PartId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity));

        var summary = new PlanCloseSummaryDto { ItemsTotal = plan.Items.Count };

        foreach (var item in plan.Items)
        {
            var produced = GetProducedQuantity(item);
            var handed = handedByPart.TryGetValue(item.PartId, out var h) ? h : 0;

            var productionRemaining = Math.Max(0, item.Quantity - produced);
            var handoverRemaining = Math.Max(0, item.Quantity - handed);

            if (productionRemaining == 0 && handoverRemaining == 0)
                summary.ItemsComplete++;
            else
                summary.ItemsIncomplete++;

            summary.RemainingProduction += productionRemaining;
            summary.RemainingHandover += handoverRemaining;
        }

        // Домен запрещает закрытие с незавершёнными операциями,
        // если диспетчер явно не подтвердил закрытие с остатками.
        plan.Close(allowIncomplete: allowIncomplete || summary.ItemsIncomplete == 0);

        await _planRepository.UpdateAsync(plan, cancellationToken);

        _logger.LogInformation(
            "План {PlanId} закрыт. Позиций: {Total}, выполнено полностью: {Complete}, невыпущено: {Production} шт, не сдано: {Handover} шт",
            planId, summary.ItemsTotal, summary.ItemsComplete, summary.RemainingProduction, summary.RemainingHandover);

        return summary;
    }

    /// <summary>
    /// Выпущено по позиции — минимум по активным операциям (тот же расчёт, что в MapToDto).
    /// </summary>
    private static int GetProducedQuantity(ProductionPlanItem item)
    {
        var activeOperations = item.PlannedOperations
            .Where(o => o.Status != PlannedOperationStatus.Skipped)
            .ToList();

        return activeOperations.Count == 0
            ? 0
            : activeOperations.Min(o => o.ActualQuantity ?? 0);
    }

    public async Task SetItemPriorityAsync(
        int planId,
        int itemId,
        int priority,
        CancellationToken cancellationToken)
    {
        if (priority < 1 || priority > 3)
            throw new ArgumentException("Приоритет должен быть 1 (срочно), 2 (обычный) или 3 (низкий)");

        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        if (plan.Status == ProductionPlanStatus.Closed)
            throw new InvalidOperationException("Нельзя менять приоритет в закрытом плане");

        var item = plan.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new KeyNotFoundException($"Позиция с ID {itemId} не найдена в плане");

        item.Priority = priority;
        await _planRepository.UpdateAsync(plan, cancellationToken);

        _logger.LogInformation("План {PlanId}, позиция {ItemId}: приоритет {Priority}", planId, itemId, priority);
    }

    public async Task<ProductionPlanDto> CreateRemainingPlanAsync(
        int sourcePlanId,
        DateTime periodStart,
        DateTime periodEnd,
        bool allowOverlap,
        string userId,
        CancellationToken cancellationToken)
    {
        var source = await _planRepository.GetByIdAsync(sourcePlanId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {sourcePlanId} не найден");

        if (source.Status == ProductionPlanStatus.Draft)
            throw new InvalidOperationException("Перебалансировка доступна для планов в работе или закрытых — черновик можно отредактировать напрямую");

        var skippedParts = new List<string>();
        var copied = 0;

        var createdPlan = await CreateAsync(periodStart, periodEnd, $"Перебалансировка остатка плана #{sourcePlanId}", allowOverlap, cancellationToken);

        foreach (var item in source.Items)
        {
            var produced = GetProducedQuantity(item);
            var remaining = Math.Max(0, item.Quantity - produced);

            if (remaining == 0)
                continue;

            try
            {
                await AddItemAsync(
                    createdPlan.Id,
                    item.PartId,
                    remaining,
                    item.SourceRequirementId,
                    cancellationToken,
                    complectationId: item.ComplectationId,
                    shipmentDate: item.ShipmentDate,
                    priority: item.Priority);
                copied++;
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("маршрут", StringComparison.OrdinalIgnoreCase))
            {
                skippedParts.Add(item.Part?.Name ?? $"Деталь #{item.PartId}");
                _logger.LogWarning(
                    "Перебалансировка плана {SourcePlanId}: позиция {PartId} пропущена — {Reason}",
                    sourcePlanId, item.PartId, ex.Message);
            }
        }

        if (copied == 0)
        {
            // Пустой план не нужен — удаляем и сообщаем причину.
            var created = await _planRepository.GetByIdAsync(createdPlan.Id, cancellationToken);
            if (created != null)
                await _planRepository.DeleteAsync(created, cancellationToken);

            throw new InvalidOperationException(
                skippedParts.Count > 0
                    ? "Нечего переносить: остаток есть только у позиций без технологического маршрута (" +
                      string.Join(", ", skippedParts) + ")"
                    : "Все позиции плана выполнены — переносить нечего");
        }

        var newPlan = await _planRepository.GetByIdAsync(createdPlan.Id, cancellationToken);
        var dto = MapToDto(newPlan!);

        if (skippedParts.Count > 0)
            dto.Notes = (dto.Notes ?? string.Empty).Trim() +
                        $" | Пропущены позиции без маршрута: {string.Join(", ", skippedParts)}";

        _logger.LogInformation(
            "План {SourcePlanId} перебалансирован в план {NewPlanId}: позиций {Copied}, пропущено {Skipped}",
            sourcePlanId, newPlan!.Id, copied, skippedParts.Count);

        return dto;
    }

    public Task AddProgressAsync(
        int planId,
        int operationId,
        int quantity,
        decimal hours,
        DateTime? entryDate,
        string? notes,
        string userId,
        CancellationToken cancellationToken)
    {
        // План + склады бригад + журнал аудита — атомарно.
        return _transactions.ExecuteAsync(
            async ct => await AddProgressCoreAsync(
                planId, operationId, quantity, hours, entryDate, notes, userId, ct),
            cancellationToken);
    }

    private async Task AddProgressCoreAsync(
        int planId,
        int operationId,
        int quantity,
        decimal hours,
        DateTime? entryDate,
        string? notes,
        string userId,
        CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        if (plan.Status != ProductionPlanStatus.Approved && plan.Status != ProductionPlanStatus.InProgress)
            throw new InvalidOperationException("Выработку можно вносить только по утверждённому или запущенному плану");

        var operation = plan.Items
            .SelectMany(i => i.PlannedOperations)
            .FirstOrDefault(o => o.Id == operationId)
            ?? throw new KeyNotFoundException($"Операция с ID {operationId} не найдена в плане");

        ValidateProgress(quantity, hours);

        // Проверяем наличие полуфабрикатов на складе бригады до сохранения выработки.
        if (quantity > 0)
            await _brigadeStockService.EnsureCanProduceAsync(plan, operation, quantity, cancellationToken);

        var entry = new OperationProgressEntry
        {
            PlannedOperationId = operation.Id,
            EntryDate = (entryDate ?? DateTime.Today).Date,
            Quantity = quantity,
            Hours = hours,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            UserId = userId ?? string.Empty,
            CreatedAt = DateTime.UtcNow
        };

        operation.AddProgress(entry);
        plan.RecalculateStatus();

        // Сначала сохраняем выработку, чтобы получить Id записи для перемещения.
        await _planRepository.UpdateAsync(plan, cancellationToken);

        if (quantity > 0)
        {
            await _brigadeStockService.RecordOutputAsync(
                plan, operation, quantity, entry, userId ?? string.Empty, notes, cancellationToken);
        }

        await _auditRepository.AddAsync(new OperationProgressAudit
        {
            PlannedOperationId = operation.Id,
            OperationProgressEntryId = entry.Id,
            Action = ProgressAuditAction.Created,
            EntryDate = entry.EntryDate,
            OldQuantity = 0,
            NewQuantity = quantity,
            OldHours = 0,
            NewHours = hours,
            UserId = userId ?? string.Empty,
            ChangedAt = DateTime.UtcNow
        }, cancellationToken);

        _logger.LogInformation(
            "План {PlanId}, операция {OperationId}: +{Qty} шт, +{Hours} ч (итого {TotalQty} шт, {TotalHours} ч)",
            planId, operationId, quantity, hours, operation.ActualQuantity, operation.ActualHours);
    }

    public Task UpdateProgressAsync(
        int planId,
        int operationId,
        int entryId,
        int quantity,
        decimal hours,
        DateTime? entryDate,
        string? notes,
        string? reason,
        string userId,
        CancellationToken cancellationToken)
    {
        // Реверс склада + правка записи + аудит — атомарно.
        return _transactions.ExecuteAsync(
            async ct => await UpdateProgressCoreAsync(
                planId, operationId, entryId, quantity, hours, entryDate, notes, reason, userId, ct),
            cancellationToken);
    }

    private async Task UpdateProgressCoreAsync(
        int planId,
        int operationId,
        int entryId,
        int quantity,
        decimal hours,
        DateTime? entryDate,
        string? notes,
        string? reason,
        string userId,
        CancellationToken cancellationToken)
    {
        ValidateProgress(quantity, hours);

        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        if (plan.Status != ProductionPlanStatus.Approved && plan.Status != ProductionPlanStatus.InProgress)
            throw new InvalidOperationException("Изменять выработку можно только по утверждённому или запущенному плану");

        var operation = plan.Items
            .SelectMany(i => i.PlannedOperations)
            .FirstOrDefault(o => o.Id == operationId)
            ?? throw new KeyNotFoundException($"Операция с ID {operationId} не найдена в плане");

        var entry = operation.ProgressEntries.FirstOrDefault(e => e.Id == entryId)
            ?? throw new KeyNotFoundException($"Запись выработки с ID {entryId} не найдена");

        var oldQuantity = entry.Quantity;
        var oldHours = entry.Hours;
        var oldDate = entry.EntryDate;
        var newDate = (entryDate ?? oldDate).Date;
        var stockChanged = quantity != oldQuantity || newDate != oldDate.Date;

        if (stockChanged)
        {
            // Отменяем старое перемещение, затем проверяем и создаём новое.
            await _brigadeStockService.ReverseOutputForEntryAsync(
                plan, operation, entry, userId ?? string.Empty, reason, cancellationToken);

            if (quantity > 0)
            {
                try
                {
                    await _brigadeStockService.EnsureCanProduceAsync(
                        plan, operation, quantity, cancellationToken);
                }
                catch
                {
                    await SafeRestoreOutputAsync(
                        plan, operation, entry, oldQuantity, userId, reason, cancellationToken);
                    throw;
                }
            }
        }

        entry.Quantity = quantity;
        entry.Hours = hours;
        entry.EntryDate = newDate;
        entry.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        RecalculateOperation(operation);

        if (stockChanged && quantity > 0)
        {
            try
            {
                await _brigadeStockService.RecordOutputAsync(
                    plan, operation, quantity, entry, userId ?? string.Empty, notes, cancellationToken);
            }
            catch
            {
                entry.Quantity = oldQuantity;
                entry.Hours = oldHours;
                entry.EntryDate = oldDate;
                RecalculateOperation(operation);

                await SafeRestoreOutputAsync(
                    plan, operation, entry, oldQuantity, userId, reason, cancellationToken);

                throw;
            }
        }

        plan.RecalculateStatus();
        await _planRepository.UpdateAsync(plan, cancellationToken);

        await _auditRepository.AddAsync(new OperationProgressAudit
        {
            PlannedOperationId = operation.Id,
            OperationProgressEntryId = entry.Id,
            Action = ProgressAuditAction.Updated,
            EntryDate = entry.EntryDate,
            OldQuantity = oldQuantity,
            NewQuantity = quantity,
            OldHours = oldHours,
            NewHours = hours,
            UserId = userId ?? string.Empty,
            ChangedAt = DateTime.UtcNow,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        }, cancellationToken);

        _logger.LogInformation(
            "План {PlanId}, операция {OperationId}: запись {EntryId} изменена {OldQty}→{NewQty} шт, {OldHours}→{NewHours} ч",
            planId, operationId, entryId, oldQuantity, quantity, oldHours, hours);
    }

    public Task DeleteProgressAsync(
        int planId,
        int operationId,
        int entryId,
        string? reason,
        string userId,
        CancellationToken cancellationToken)
    {
        // Реверс склада + удаление записи + аудит — атомарно.
        return _transactions.ExecuteAsync(
            async ct => await DeleteProgressCoreAsync(
                planId, operationId, entryId, reason, userId, ct),
            cancellationToken);
    }

    private async Task DeleteProgressCoreAsync(
        int planId,
        int operationId,
        int entryId,
        string? reason,
        string userId,
        CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        if (plan.Status != ProductionPlanStatus.Approved && plan.Status != ProductionPlanStatus.InProgress)
            throw new InvalidOperationException("Удалять выработку можно только по утверждённому или запущенному плану");

        var operation = plan.Items
            .SelectMany(i => i.PlannedOperations)
            .FirstOrDefault(o => o.Id == operationId)
            ?? throw new KeyNotFoundException($"Операция с ID {operationId} не найдена в плане");

        var entry = operation.ProgressEntries.FirstOrDefault(e => e.Id == entryId)
            ?? throw new KeyNotFoundException($"Запись выработки с ID {entryId} не найдена");

        var oldQuantity = entry.Quantity;
        var oldHours = entry.Hours;
        var oldDate = entry.EntryDate;

        await _brigadeStockService.ReverseOutputForEntryAsync(
            plan, operation, entry, userId ?? string.Empty, reason, cancellationToken);

        operation.ProgressEntries.Remove(entry);
        RecalculateOperation(operation);
        plan.RecalculateStatus();

        await _planRepository.UpdateAsync(plan, cancellationToken);

        await _auditRepository.AddAsync(new OperationProgressAudit
        {
            PlannedOperationId = operation.Id,
            OperationProgressEntryId = entryId,
            Action = ProgressAuditAction.Deleted,
            EntryDate = oldDate,
            OldQuantity = oldQuantity,
            NewQuantity = 0,
            OldHours = oldHours,
            NewHours = 0,
            UserId = userId ?? string.Empty,
            ChangedAt = DateTime.UtcNow,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        }, cancellationToken);

        _logger.LogInformation(
            "План {PlanId}, операция {OperationId}: запись выработки {EntryId} удалена ({Qty} шт, {Hours} ч)",
            planId, operationId, entryId, oldQuantity, oldHours);
    }

    public Task HandoverOperationToWarehouseAsync(
        int planId,
        int operationId,
        int quantity,
        string userId,
        CancellationToken cancellationToken)
    {
        return _transactions.ExecuteAsync(
            async ct => await HandoverOperationCoreAsync(
                planId, operationId, quantity, userId, ct),
            cancellationToken);
    }

    private async Task HandoverOperationCoreAsync(
        int planId,
        int operationId,
        int quantity,
        string userId,
        CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        if (plan.Status != ProductionPlanStatus.InProgress)
            throw new InvalidOperationException("Сдача на склад доступна после перевода плана в работу");

        var operation = plan.Items
            .SelectMany(i => i.PlannedOperations)
            .FirstOrDefault(o => o.Id == operationId)
            ?? throw new KeyNotFoundException($"Операция с ID {operationId} не найдена в плане");

        await _brigadeStockService.HandoverToFinishedGoodsAsync(
            plan, operation, quantity, userId ?? string.Empty, cancellationToken);

        _logger.LogInformation(
            "План {PlanId}, операция {OperationId}: сдано на склад ГП {Qty} шт",
            planId, operationId, quantity);
    }

    public Task ReturnFromFinishedGoodsAsync(
        int planId,
        int operationId,
        int quantity,
        string userId,
        string? notes,
        CancellationToken cancellationToken)
    {
        // Склад ГП (отгрузка) + склад бригады + журнал перемещений — атомарно.
        return _transactions.ExecuteAsync(
            async ct => await ReturnFromFinishedGoodsCoreAsync(
                planId, operationId, quantity, userId, notes, ct),
            cancellationToken);
    }

    private async Task ReturnFromFinishedGoodsCoreAsync(
        int planId,
        int operationId,
        int quantity,
        string userId,
        string? notes,
        CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        if (plan.Status == ProductionPlanStatus.Draft || plan.Status == ProductionPlanStatus.Approved)
            throw new InvalidOperationException("Корректировка сдачи доступна после перевода плана в работу");

        if (plan.Status == ProductionPlanStatus.Closed)
            throw new InvalidOperationException("Нельзя корректировать сдачу по закрытому плану");

        var operation = plan.Items
            .SelectMany(i => i.PlannedOperations)
            .FirstOrDefault(o => o.Id == operationId)
            ?? throw new KeyNotFoundException($"Операция с ID {operationId} не найдена в плане");

        await _brigadeStockService.ReturnFromFinishedGoodsAsync(
            plan, operation, quantity, userId, notes, cancellationToken);

        _logger.LogInformation(
            "План {PlanId}, операция {OperationId}: возврат со склада ГП {Qty} шт",
            planId, operationId, quantity);
    }

    private async Task SafeRestoreOutputAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        OperationProgressEntry entry,
        int quantity,
        string userId,
        string? reason,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            return;

        try
        {
            await _brigadeStockService.RecordOutputAsync(
                plan, operation, quantity, entry, userId ?? string.Empty, reason, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Не удалось восстановить перемещение по операции {OperationId} после ошибки изменения выработки",
                operation.Id);
        }
    }

    private static void ValidateProgress(int quantity, decimal hours)
    {
        if (quantity < 0)
            throw new ArgumentException("Количество не может быть отрицательным");

        if (hours < 0)
            throw new ArgumentException("Часы не могут быть отрицательными");

        if (quantity == 0 && hours == 0)
            throw new ArgumentException("Укажите количество или часы");
    }

    private static void RecalculateOperation(PlannedOperation operation)
    {
        if (operation.Status == PlannedOperationStatus.Skipped)
            return;

        var quantity = operation.ProgressEntries.Sum(e => e.Quantity);
        var hours = operation.ProgressEntries.Sum(e => e.Hours);

        operation.ActualQuantity = quantity;
        operation.ActualHours = hours;

        if (operation.PlannedQuantity > 0 && quantity >= operation.PlannedQuantity)
        {
            operation.Status = PlannedOperationStatus.Completed;
            operation.CompletedAt ??= DateTime.UtcNow;
        }
        else if (quantity > 0 || hours > 0)
        {
            operation.Status = PlannedOperationStatus.InProgress;
            operation.CompletedAt = null;
        }
        else
        {
            operation.Status = PlannedOperationStatus.Pending;
            operation.CompletedAt = null;
        }
    }

    public Task SkipOperationAsync(
        int planId,
        int operationId,
        string reason,
        string userId,
        CancellationToken cancellationToken)
    {
        // Пропуск + перенос полуфабрикатов на следующий передел — атомарно.
        return _transactions.ExecuteAsync(
            async ct => await SkipOperationCoreAsync(
                planId, operationId, reason, userId, ct),
            cancellationToken);
    }

    private async Task SkipOperationCoreAsync(
        int planId,
        int operationId,
        string reason,
        string userId,
        CancellationToken cancellationToken)
    {
        var plan = await _planRepository.GetByIdAsync(planId, cancellationToken)
            ?? throw new KeyNotFoundException($"Производственный план с ID {planId} не найден");

        var operation = plan.Items
            .SelectMany(i => i.PlannedOperations)
            .FirstOrDefault(o => o.Id == operationId)
            ?? throw new KeyNotFoundException($"Операция с ID {operationId} не найдена в плане");

        // Позиция маршрута пропускаемой операции ДО исключения из маршрута —
        // отсюда берём следующую активную операцию для передачи полуфабрикатов.
        var route = operation.ProductionPlanItem.PlannedOperations
            .Where(o => o.Status != PlannedOperationStatus.Skipped)
            .OrderBy(o => o.PartOperation?.SequenceNumber ?? int.MaxValue)
            .ThenBy(o => o.Id)
            .ToList();
        var index = route.FindIndex(o => o.Id == operation.Id);
        var nextOperation = index >= 0 && index < route.Count - 1
            ? route[index + 1]
            : null;

        operation.Skip(reason);
        plan.RecalculateStatus();
        await _planRepository.UpdateAsync(plan, cancellationToken);

        // Полуфабрикаты, ждущие входа в пропускаемую операцию, передаём дальше по маршруту.
        if (nextOperation != null)
        {
            await _brigadeStockService.RebalanceAfterSkipAsync(
                operation, nextOperation.BrigadeId, userId ?? string.Empty, reason, cancellationToken);
        }
    }

    public async Task<List<BrigadeWorkloadDto>> GetWorkloadByBrigadeAsync(
        DateTime periodStart,
        DateTime periodEnd,
        CancellationToken cancellationToken)
    {
        var plans = await _planRepository.GetAllAsync(cancellationToken);

        var relevantPlans = plans.Where(p =>
            p.PeriodStart < periodEnd.Date && p.PeriodEnd > periodStart.Date).ToList();

        var workload = new Dictionary<int, BrigadeWorkloadDto>();

        foreach (var plan in relevantPlans)
        {
            foreach (var item in plan.Items)
            {
                foreach (var op in item.PlannedOperations)
                {
                    if (!workload.TryGetValue(op.BrigadeId, out var dto))
                    {
                        dto = new BrigadeWorkloadDto
                        {
                            BrigadeId = op.BrigadeId,
                            BrigadeName = op.Brigade?.Name ?? string.Empty
                        };
                        workload[op.BrigadeId] = dto;
                    }

                    dto.TotalPlannedHours += op.PlannedHours;
                    dto.TotalActualHours += op.ActualHours ?? 0;
                    dto.OperationsCount++;
                    if (op.Status == PlannedOperationStatus.Completed)
                        dto.CompletedCount++;
                }
            }
        }

        return workload.Values.OrderBy(w => w.BrigadeName).ToList();
    }

    private static ProductionPlanDto MapToDto(
        ProductionPlan plan,
        IReadOnlyDictionary<int, int>? handedByPart = null)
    {
        var items = plan.Items.Select(i =>
        {
            var activeOperations = i.PlannedOperations
                .Where(o => o.Status != PlannedOperationStatus.Skipped)
                .ToList();
            var produced = activeOperations.Count == 0
                ? 0
                : activeOperations.Min(o => o.ActualQuantity ?? 0);
            var handed = handedByPart != null && handedByPart.TryGetValue(i.PartId, out var h) ? h : 0;

            return new ProductionPlanItemDto
            {
                Id = i.Id,
                PartId = i.PartId,
                PartName = i.Part?.Name ?? string.Empty,
                ChapterName = i.Part?.Chapter?.Name ?? string.Empty,
                Quantity = i.Quantity,
                SourceRequirementId = i.SourceRequirementId,
                ComplectationId = i.ComplectationId,
                ComplectationNumber = i.Complectation?.Number,
                ShipmentDate = i.ShipmentDate,
                Priority = i.Priority,
                ProducedQuantity = produced,
                HandedOverQuantity = handed,
                PlannedOperations = i.PlannedOperations.Select(o => new PlannedOperationDto
                {
                    Id = o.Id,
                    ProductionPlanItemId = o.ProductionPlanItemId,
                    PartOperationId = o.PartOperationId,
                    OperationTypeCode = o.PartOperation?.OperationType?.Code ?? string.Empty,
                    OperationTypeName = o.PartOperation?.OperationType?.Name ?? string.Empty,
                    BrigadeId = o.BrigadeId,
                    BrigadeName = o.Brigade?.Name ?? string.Empty,
                    PlannedQuantity = o.PlannedQuantity,
                    PlannedHours = o.PlannedHours,
                    Status = o.Status.ToString(),
                    StatusCode = (int)o.Status,
                    ActualHours = o.ActualHours,
                    ActualQuantity = o.ActualQuantity,
                    CompletedAt = o.CompletedAt,
                    SkipReason = o.SkipReason,
                    ProgressEntries = o.ProgressEntries
                        .OrderByDescending(e => e.EntryDate)
                        .ThenByDescending(e => e.Id)
                        .Select(e => new OperationProgressEntryDto
                        {
                            Id = e.Id,
                            EntryDate = e.EntryDate,
                            Quantity = e.Quantity,
                            Hours = e.Hours,
                            Notes = e.Notes,
                            UserId = e.UserId,
                            CreatedAt = e.CreatedAt
                        }).ToList()
                }).OrderBy(o => o.Id).ToList(),
                TotalPlannedHours = i.PlannedOperations.Sum(o => o.PlannedHours)
            };
        }).ToList();

        var allOps = items.SelectMany(i => i.PlannedOperations).ToList();

        return new ProductionPlanDto
        {
            Id = plan.Id,
            PeriodStart = plan.PeriodStart,
            PeriodEnd = plan.PeriodEnd,
            Status = plan.Status.ToString(),
            StatusCode = (int)plan.Status,
            Kind = plan.Kind.ToString(),
            KindCode = (int)plan.Kind,
            Notes = plan.Notes,
            Items = items,
            TotalPlannedHours = allOps.Sum(o => o.PlannedHours),
            TotalOperations = allOps.Count,
            CompletedOperations = allOps.Count(o => o.StatusCode == (int)PlannedOperationStatus.Completed)
        };
    }
}
