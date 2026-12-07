using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Domain.Entities.Planning;
using Microsoft.Extensions.Logging;

namespace ComplectGroup.Application.Services;

/// <summary>
/// Перемещение полуфабрикатов по промежуточным складам бригад.
///
/// Схема движения:
///   выпуск операции → полуфабрикат на склад следующей бригады;
///   выпуск финальной операции → готовая продукция на склад своей бригады;
///   сдача финальной операции → склад готовой продукции.
/// </summary>
public class BrigadeStockService : IBrigadeStockService
{
    private readonly IBrigadeWarehouseRepository _warehouseRepository;
    private readonly IBrigadeTransferRepository _transferRepository;
    private readonly IWarehouseService _warehouseService;
    private readonly IDbTransactionRunner _transactions;
    private readonly ILogger<BrigadeStockService> _logger;

    public BrigadeStockService(
        IBrigadeWarehouseRepository warehouseRepository,
        IBrigadeTransferRepository transferRepository,
        IWarehouseService warehouseService,
        IDbTransactionRunner transactions,
        ILogger<BrigadeStockService> logger)
    {
        _warehouseRepository = warehouseRepository;
        _transferRepository = transferRepository;
        _warehouseService = warehouseService;
        _transactions = transactions;
        _logger = logger;
    }

    public async Task<int> GetAvailableAsync(
        int brigadeId,
        int partId,
        CancellationToken cancellationToken)
    {
        var warehouse = await _warehouseRepository.GetByBrigadeIdAsync(brigadeId, cancellationToken);
        if (warehouse == null)
            return 0;

        var stock = await _warehouseRepository.GetStockItemAsync(
            warehouse.Id, partId, BrigadeStockKind.SemiFinished, cancellationToken);

        return stock?.Quantity ?? 0;
    }

    public async Task<List<BrigadeStockDto>> GetStockAsync(
        int brigadeId,
        CancellationToken cancellationToken)
    {
        var warehouse = await _warehouseRepository.GetByBrigadeIdAsync(brigadeId, cancellationToken);
        if (warehouse == null)
            return new List<BrigadeStockDto>();

        var items = await _warehouseRepository.GetStockItemsAsync(warehouse.Id, cancellationToken);

        return items.Select(item => new BrigadeStockDto
        {
            PartId = item.PartId,
            PartName = item.Part?.Name ?? $"Деталь #{item.PartId}",
            ChapterName = item.Part?.Chapter?.Name ?? string.Empty,
            Quantity = item.Quantity,
            Kind = item.Kind == BrigadeStockKind.Finished ? "Готовая продукция" : "Полуфабрикат",
            KindCode = (int)item.Kind,
            LastModifiedDate = item.LastModifiedDate
        }).ToList();
    }

    public async Task EnsureCanProduceAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            return;

        var route = GetRoute(operation);
        var index = route.FindIndex(o => o.Id == operation.Id);

        // Первая операция получает заготовки не из склада бригады.
        if (index <= 0)
            return;

        var available = await GetAvailableAsync(
            operation.BrigadeId,
            operation.ProductionPlanItem.PartId,
            cancellationToken);

        if (available < quantity)
            throw new InvalidOperationException(
                $"На складе бригады «{operation.Brigade?.Name ?? operation.BrigadeId.ToString()}» " +
                $"недостаточно деталей «{operation.ProductionPlanItem.Part?.Name}»: " +
                $"доступно {available} шт, требуется {quantity} шт. " +
                "Дождитесь передачи с предыдущего передела.");
    }

    public Task RecordOutputAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        OperationProgressEntry entry,
        string userId,
        string? notes,
        CancellationToken cancellationToken)
    {
        return _transactions.ExecuteAsync(
            async ct => await RecordOutputCoreAsync(
                plan, operation, quantity, entry, userId, notes, ct),
            cancellationToken);
    }

    private async Task RecordOutputCoreAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        OperationProgressEntry entry,
        string userId,
        string? notes,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            return;

        var route = GetRoute(operation);
        var index = route.FindIndex(o => o.Id == operation.Id);
        if (index < 0)
            return;

        var previous = index > 0 ? route[index - 1] : null;
        var next = index < route.Count - 1 ? route[index + 1] : null;

        var item = operation.ProductionPlanItem;
        var partId = item.PartId;
        var planId = item.ProductionPlanId;

        BrigadeWarehouse? fromWarehouse = null;
        BrigadeWarehouse toWarehouse;
        BrigadeStockKind toKind;
        BrigadeTransferKind kind;

        if (next != null)
        {
            // Промежуточный передел: списываем вход и передаём полуфабрикат
            // на склад следующей бригады.
            if (previous != null)
            {
                fromWarehouse = await _warehouseRepository.GetOrCreateAsync(
                    operation.BrigadeId, cancellationToken);

                await ConsumeAsync(
                    fromWarehouse, partId, BrigadeStockKind.SemiFinished, quantity, cancellationToken);
            }

            toWarehouse = await _warehouseRepository.GetOrCreateAsync(
                next.BrigadeId, cancellationToken);
            toKind = BrigadeStockKind.SemiFinished;
            kind = BrigadeTransferKind.ToNextBrigade;
        }
        else
        {
            // Финальный передел: списываем вход и выпускаем готовую продукцию
            // на склад своей бригады, откуда она сдаётся на склад ГП.
            if (previous != null)
            {
                fromWarehouse = await _warehouseRepository.GetOrCreateAsync(
                    operation.BrigadeId, cancellationToken);

                await ConsumeAsync(
                    fromWarehouse, partId, BrigadeStockKind.SemiFinished, quantity, cancellationToken);
            }

            toWarehouse = await _warehouseRepository.GetOrCreateAsync(
                operation.BrigadeId, cancellationToken);
            toKind = BrigadeStockKind.Finished;
            kind = BrigadeTransferKind.ProductionOutput;
        }

        await AddAsync(toWarehouse, partId, toKind, quantity, cancellationToken);

        var transfer = new BrigadeTransfer
        {
            TransferDate = entry.EntryDate.Date,
            PartId = partId,
            Part = null!,
            Quantity = quantity,
            Kind = kind,
            FromBrigadeWarehouseId = fromWarehouse?.Id,
            ToBrigadeWarehouseId = toWarehouse.Id,
            ProductionPlanId = planId,
            PlannedOperationId = operation.Id,
            OperationProgressEntryId = entry.Id,
            UserId = userId ?? string.Empty,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await _transferRepository.AddAsync(transfer, cancellationToken);

        _logger.LogInformation(
            "План {PlanId}, операция {OperationId}: {Qty} шт детали {PartId} перемещено ({Kind})",
            planId, operation.Id, quantity, partId, kind);
    }

    public Task ReverseOutputForEntryAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        OperationProgressEntry entry,
        string userId,
        string? reason,
        CancellationToken cancellationToken)
    {
        return _transactions.ExecuteAsync(
            async ct => await ReverseOutputForEntryCoreAsync(
                plan, operation, entry, userId, reason, ct),
            cancellationToken);
    }

    private async Task ReverseOutputForEntryCoreAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        OperationProgressEntry entry,
        string userId,
        string? reason,
        CancellationToken cancellationToken)
    {
        var transfer = await _transferRepository.GetByProgressEntryIdAsync(
            entry.Id, cancellationToken);

        if (transfer == null)
        {
            // У финальной операции после предыдущего передела нет отдельного
            // перемещения. Запрещаем менять выработку, если уже была сдача на склад.
            if (await _transferRepository.HasHandoverAsync(operation.Id, cancellationToken))
            {
                throw new InvalidOperationException(
                    "Нельзя изменить или удалить выработку: по операции уже была сдача " +
                    "на склад готовой продукции. Сначала оформите корректировку сдачи.");
            }

            return;
        }

        // Убираем выпуск с целевого склада.
        if (transfer.ToBrigadeWarehouseId.HasValue)
        {
            var toWarehouse = await _warehouseRepository.GetByIdAsync(
                transfer.ToBrigadeWarehouseId.Value, cancellationToken)
                ?? throw new InvalidOperationException("Склад-получатель перемещения не найден");

            var toKind = transfer.Kind == BrigadeTransferKind.ProductionOutput
                ? BrigadeStockKind.Finished
                : BrigadeStockKind.SemiFinished;

            var toStock = await _warehouseRepository.GetStockItemAsync(
                toWarehouse.Id, transfer.PartId, toKind, cancellationToken);

            if (toStock == null || toStock.Quantity < transfer.Quantity)
            {
                throw new InvalidOperationException(
                    "Нельзя изменить или удалить выработку: полуфабрикаты уже переданы " +
                    "дальше по маршруту или сданы на склад. Сначала оформите корректировку.");
            }

            toStock.Quantity -= transfer.Quantity;
            await _warehouseRepository.UpdateStockItemAsync(toStock, cancellationToken);
        }

        // Возвращаем вход на склад текущей бригады.
        if (transfer.FromBrigadeWarehouseId.HasValue)
        {
            var fromWarehouse = await _warehouseRepository.GetByIdAsync(
                transfer.FromBrigadeWarehouseId.Value, cancellationToken)
                ?? throw new InvalidOperationException("Склад-источник перемещения не найден");

            await AddAsync(
                fromWarehouse, transfer.PartId, BrigadeStockKind.SemiFinished,
                transfer.Quantity, cancellationToken);
        }

        transfer.IsReversed = true;
        transfer.ReversedAt = DateTime.UtcNow;
        transfer.ReversedBy = userId ?? string.Empty;
        transfer.Notes = string.IsNullOrWhiteSpace(reason)
            ? transfer.Notes
            : $"{transfer.Notes} | Отмена: {reason.Trim()}";

        await _transferRepository.UpdateAsync(transfer, cancellationToken);

        _logger.LogInformation(
            "План {PlanId}, операция {OperationId}: перемещение {TransferId} отменено",
            plan.Id, operation.Id, transfer.Id);
    }

    public Task HandoverToFinishedGoodsAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        string userId,
        CancellationToken cancellationToken)
    {
        return _transactions.ExecuteAsync(
            async ct => await HandoverToFinishedGoodsCoreAsync(
                plan, operation, quantity, userId, ct),
            cancellationToken);
    }

    private async Task HandoverToFinishedGoodsCoreAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        string userId,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            throw new ArgumentException("Количество для сдачи должно быть больше 0");

        var route = GetRoute(operation);
        var index = route.FindIndex(o => o.Id == operation.Id);

        if (index < 0 || index != route.Count - 1)
        {
            throw new InvalidOperationException(
                "Сдача на склад готовой продукции доступна только для финальной операции маршрута");
        }

        var partId = operation.ProductionPlanItem.PartId;
        var planId = operation.ProductionPlanItem.ProductionPlanId;

        var warehouse = await _warehouseRepository.GetOrCreateAsync(
            operation.BrigadeId, cancellationToken);

        var stock = await _warehouseRepository.GetStockItemAsync(
            warehouse.Id, partId, BrigadeStockKind.Finished, cancellationToken);

        var available = stock?.Quantity ?? 0;
        if (available < quantity)
        {
            throw new InvalidOperationException(
                $"На складе бригады «{warehouse.Name}» недостаточно готовых деталей: " +
                $"доступно {available} шт, требуется {quantity} шт.");
        }

        stock!.Quantity -= quantity;
        await _warehouseRepository.UpdateStockItemAsync(stock, cancellationToken);

        var partName = operation.ProductionPlanItem.Part?.Name ?? $"Деталь #{partId}";
        await _warehouseService.ReceiveAsync(
            partId,
            quantity,
            $"Сдача из плана #{planId}: {partName}, операция {operation.PartOperation?.OperationType?.Name ?? operation.PartOperationId.ToString()}",
            userId ?? string.Empty,
            cancellationToken,
            ReceiptSource.FromPlan,
            planId);

        var transfer = new BrigadeTransfer
        {
            TransferDate = DateTime.Today,
            PartId = partId,
            Part = null!,
            Quantity = quantity,
            Kind = BrigadeTransferKind.ToFinishedGoods,
            FromBrigadeWarehouseId = warehouse.Id,
            ToBrigadeWarehouseId = null,
            ProductionPlanId = planId,
            PlannedOperationId = operation.Id,
            UserId = userId ?? string.Empty,
            Notes = "Сдача на склад готовой продукции",
            CreatedAt = DateTime.UtcNow
        };

        await _transferRepository.AddAsync(transfer, cancellationToken);

        _logger.LogInformation(
            "План {PlanId}, операция {OperationId}: сдано на склад ГП {Qty} шт детали {PartId}",
            planId, operation.Id, quantity, partId);
    }

    public Task ReturnFromFinishedGoodsAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        string userId,
        string? notes,
        CancellationToken cancellationToken)
    {
        return _transactions.ExecuteAsync(
            async ct => await ReturnFromFinishedGoodsCoreAsync(
                plan, operation, quantity, userId, notes, ct),
            cancellationToken);
    }

    private async Task ReturnFromFinishedGoodsCoreAsync(
        ProductionPlan plan,
        PlannedOperation operation,
        int quantity,
        string userId,
        string? notes,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            throw new ArgumentException("Количество возврата должно быть больше 0");

        var route = GetRoute(operation);
        var index = route.FindIndex(o => o.Id == operation.Id);

        if (index < 0 || index != route.Count - 1)
        {
            throw new InvalidOperationException(
                "Возврат со склада готовой продукции доступен только для финальной операции маршрута");
        }

        var totals = await _transferRepository.GetHandoverTotalsAsync(
            new[] { operation.Id }, cancellationToken);
        var netHanded = totals.TryGetValue(operation.Id, out var net) ? net : 0;

        if (quantity > netHanded)
        {
            throw new InvalidOperationException(
                $"Нельзя вернуть больше, чем сдано на склад: чистая сдача по операции {netHanded} шт");
        }

        var item = operation.ProductionPlanItem;
        var partId = item.PartId;
        var planId = item.ProductionPlanId;

        var warehouse = await _warehouseRepository.GetOrCreateAsync(
            operation.BrigadeId, cancellationToken);
        var brigadeName = operation.Brigade?.Name ?? warehouse.Name;

        // Со склада ГП деталь отгружается обратно в производство —
        // остаётся запись в истории отгрузок склада.
        await _warehouseService.ShipWithoutPositionAsync(
            partId,
            quantity,
            $"Возврат из плана #{planId} на склад бригады «{brigadeName}»",
            userId ?? string.Empty,
            cancellationToken);

        // Готовая продукция возвращается на склад бригады.
        await AddAsync(warehouse, partId, BrigadeStockKind.Finished, quantity, cancellationToken);

        var transfer = new BrigadeTransfer
        {
            TransferDate = DateTime.Today,
            PartId = partId,
            Part = null!,
            Quantity = quantity,
            Kind = BrigadeTransferKind.ReturnFromFinishedGoods,
            FromBrigadeWarehouseId = null,
            ToBrigadeWarehouseId = warehouse.Id,
            ProductionPlanId = planId,
            PlannedOperationId = operation.Id,
            UserId = userId ?? string.Empty,
            Notes = string.IsNullOrWhiteSpace(notes) ? "Корректировка сдачи" : notes.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await _transferRepository.AddAsync(transfer, cancellationToken);

        _logger.LogInformation(
            "План {PlanId}, операция {OperationId}: возврат со склада ГП {Qty} шт детали {PartId}",
            planId, operation.Id, quantity, partId);
    }

    public Task RebalanceAfterSkipAsync(
        PlannedOperation skippedOperation,
        int? nextBrigadeId,
        string userId,
        string? reason,
        CancellationToken cancellationToken)
    {
        return _transactions.ExecuteAsync(
            async ct => await RebalanceAfterSkipCoreAsync(
                skippedOperation, nextBrigadeId, userId, reason, ct),
            cancellationToken);
    }

    private async Task RebalanceAfterSkipCoreAsync(
        PlannedOperation skippedOperation,
        int? nextBrigadeId,
        string userId,
        string? reason,
        CancellationToken cancellationToken)
    {
        // Нет следующего передела (пропущена финальная операция) или следующая
        // операция у той же бригады — перемещать нечего.
        if (nextBrigadeId == null || nextBrigadeId == skippedOperation.BrigadeId)
            return;

        var item = skippedOperation.ProductionPlanItem;
        var partId = item.PartId;

        var warehouse = await _warehouseRepository.GetOrCreateAsync(
            skippedOperation.BrigadeId, cancellationToken);

        var stock = await _warehouseRepository.GetStockItemAsync(
            warehouse.Id, partId, BrigadeStockKind.SemiFinished, cancellationToken);

        if (stock == null || stock.Quantity <= 0)
            return;

        var quantity = stock.Quantity;
        stock.Quantity = 0;
        await _warehouseRepository.UpdateStockItemAsync(stock, cancellationToken);

        var nextWarehouse = await _warehouseRepository.GetOrCreateAsync(
            nextBrigadeId.Value, cancellationToken);
        await AddAsync(
            nextWarehouse, partId, BrigadeStockKind.SemiFinished, quantity, cancellationToken);

        var transfer = new BrigadeTransfer
        {
            TransferDate = DateTime.Today,
            PartId = partId,
            Part = null!,
            Quantity = quantity,
            Kind = BrigadeTransferKind.ToNextBrigade,
            FromBrigadeWarehouseId = warehouse.Id,
            ToBrigadeWarehouseId = nextWarehouse.Id,
            ProductionPlanId = item.ProductionPlanId,
            PlannedOperationId = skippedOperation.Id,
            UserId = userId ?? string.Empty,
            Notes = "Пропуск операции" + (string.IsNullOrWhiteSpace(reason) ? "" : ": " + reason.Trim()),
            CreatedAt = DateTime.UtcNow
        };

        await _transferRepository.AddAsync(transfer, cancellationToken);

        _logger.LogInformation(
            "Операция {OperationId} пропущена: {Qty} шт детали {PartId} передано со склада бригады {FromBrigade} на склад бригады {ToBrigade}",
            skippedOperation.Id, quantity, partId,
            warehouse.BrigadeId, nextWarehouse.BrigadeId);
    }

    private async Task AddAsync(
        BrigadeWarehouse warehouse,
        int partId,
        BrigadeStockKind kind,
        int quantity,
        CancellationToken cancellationToken)
    {
        var stock = await _warehouseRepository.GetStockItemAsync(
            warehouse.Id, partId, kind, cancellationToken);

        if (stock == null)
        {
            await _warehouseRepository.AddStockItemAsync(new BrigadeStockItem
            {
                BrigadeWarehouseId = warehouse.Id,
                PartId = partId,
                Part = null!,
                Kind = kind,
                Quantity = quantity,
                LastModifiedDate = DateTime.UtcNow
            }, cancellationToken);
        }
        else
        {
            stock.Quantity += quantity;
            await _warehouseRepository.UpdateStockItemAsync(stock, cancellationToken);
        }
    }

    private async Task ConsumeAsync(
        BrigadeWarehouse warehouse,
        int partId,
        BrigadeStockKind kind,
        int quantity,
        CancellationToken cancellationToken)
    {
        var stock = await _warehouseRepository.GetStockItemAsync(
            warehouse.Id, partId, kind, cancellationToken);

        var available = stock?.Quantity ?? 0;
        if (available < quantity)
        {
            throw new InvalidOperationException(
                $"На складе бригады «{warehouse.Name}» недостаточно деталей " +
                $"#{partId}: доступно {available} шт, требуется {quantity} шт. " +
                "Дождитесь передачи с предыдущего передела.");
        }

        stock!.Quantity -= quantity;
        await _warehouseRepository.UpdateStockItemAsync(stock, cancellationToken);
    }

    private static List<PlannedOperation> GetRoute(PlannedOperation operation)
    {
        var item = operation.ProductionPlanItem;
        if (item == null)
            return new List<PlannedOperation>();

        return item.PlannedOperations
            .Where(o => o.Status != PlannedOperationStatus.Skipped)
            .OrderBy(o => o.PartOperation?.SequenceNumber ?? int.MaxValue)
            .ThenBy(o => o.Id)
            .ToList();
    }
}
