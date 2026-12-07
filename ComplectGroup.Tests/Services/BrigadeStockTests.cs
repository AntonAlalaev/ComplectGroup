using ComplectGroup.Application.Interfaces;
using ComplectGroup.Application.Services;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Data;
using ComplectGroup.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ComplectGroup.Tests.Services;

/// <summary>
/// Интеграционные тесты движения полуфабрикатов по складам бригад
/// и журнала изменений дневной выработки.
/// </summary>
public class BrigadeStockTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private Mock<IWarehouseService> _warehouse = null!;
    private ProductionPlanService _service = null!;
    private Part _part = null!;
    private Brigade _brigade1 = null!;
    private Brigade _brigade2 = null!;
    private Brigade _brigade3 = null!;
    private ProductionPlan _plan = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        await _context.Database.EnsureCreatedAsync();

        var chapter = new Chapter { Name = "Раздел" };
        _part = new Part { Name = "Вал", Chapter = chapter };

        _brigade1 = new Brigade { Name = "Заготовительная" };
        _brigade2 = new Brigade { Name = "Механическая" };
        _brigade3 = new Brigade { Name = "Сборочная" };

        var operationType1 = new OperationType { Code = "CUT", Name = "Резка" };
        var operationType2 = new OperationType { Code = "TURN", Name = "Токарная" };
        var operationType3 = new OperationType { Code = "ASSY", Name = "Сборка" };

        _context.AddRange(
            chapter, _part,
            _brigade1, _brigade2, _brigade3,
            operationType1, operationType2, operationType3);
        await _context.SaveChangesAsync();

        _context.PartOperations.AddRange(
            new PartOperation
            {
                PartId = _part.Id,
                BrigadeId = _brigade1.Id,
                OperationTypeId = operationType1.Id,
                SequenceNumber = 1,
                PlannedLaborHours = 0.5m,
                IsActive = true
            },
            new PartOperation
            {
                PartId = _part.Id,
                BrigadeId = _brigade2.Id,
                OperationTypeId = operationType2.Id,
                SequenceNumber = 2,
                PlannedLaborHours = 1m,
                IsActive = true
            },
            new PartOperation
            {
                PartId = _part.Id,
                BrigadeId = _brigade3.Id,
                OperationTypeId = operationType3.Id,
                SequenceNumber = 3,
                PlannedLaborHours = 2m,
                IsActive = true
            });
        await _context.SaveChangesAsync();

        _warehouse = new Mock<IWarehouseService>();

        _service = new ProductionPlanService(
            new ProductionPlanRepository(_context),
            new PartRepository(_context),
            new PartOperationRepository(_context),
            new ReceiptTransactionRepository(_context),
            _warehouse.Object,
            new BrigadeStockService(
                new BrigadeWarehouseRepository(_context),
                new BrigadeTransferRepository(_context),
                _warehouse.Object,
                new DbTransactionRunner(_context),
                NullLogger<BrigadeStockService>.Instance),
            new OperationProgressAuditRepository(_context),
            new DbTransactionRunner(_context),
            NullLogger<ProductionPlanService>.Instance);

        var created = await _service.CreateAsync(
            DateTime.Today, DateTime.Today.AddDays(7), null, true, default);
        var withItem = await _service.AddItemAsync(created.Id, _part.Id, 20, null, default);

        _plan = await _context.ProductionPlans
            .Include(p => p.Items)
            .FirstAsync(p => p.Id == withItem.Id);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private async Task<PlannedOperation> GetOperationAsync(int sequence)
    {
        var operation = await _context.PlannedOperations
            .Include(o => o.PartOperation)
            .Where(o => o.ProductionPlanItem.ProductionPlanId == _plan.Id)
            .FirstAsync(o => o.PartOperation.SequenceNumber == sequence);

        return operation;
    }

    private async Task StartPlanAsync()
    {
        await _service.ApproveAsync(_plan.Id, default);
        await _service.StartAsync(_plan.Id, default);
    }

    private async Task<int> GetStockAsync(int brigadeId, BrigadeStockKind kind)
    {
        var warehouse = await _context.BrigadeWarehouses
            .FirstOrDefaultAsync(w => w.BrigadeId == brigadeId);

        if (warehouse == null)
            return 0;

        var stock = await _context.BrigadeStockItems
            .FirstOrDefaultAsync(s => s.BrigadeWarehouseId == warehouse.Id
                                      && s.PartId == _part.Id
                                      && s.Kind == kind);

        return stock?.Quantity ?? 0;
    }

    [Fact]
    public async Task Production_MovesSemiFinishedThroughBrigadeWarehouses_AndHandsOverFinishedGoods()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);
        var op2 = await GetOperationAsync(2);
        var op3 = await GetOperationAsync(3);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 10, 5m, DateTime.Today, null, "user", default);

        Assert.Equal(10, await GetStockAsync(_brigade2.Id, BrigadeStockKind.SemiFinished));
        Assert.Equal(0, await GetStockAsync(_brigade1.Id, BrigadeStockKind.SemiFinished));

        await _service.AddProgressAsync(_plan.Id, op2.Id, 10, 10m, DateTime.Today, null, "user", default);

        Assert.Equal(0, await GetStockAsync(_brigade2.Id, BrigadeStockKind.SemiFinished));
        Assert.Equal(10, await GetStockAsync(_brigade3.Id, BrigadeStockKind.SemiFinished));

        await _service.AddProgressAsync(_plan.Id, op3.Id, 10, 20m, DateTime.Today, null, "user", default);

        Assert.Equal(0, await GetStockAsync(_brigade3.Id, BrigadeStockKind.SemiFinished));
        Assert.Equal(10, await GetStockAsync(_brigade3.Id, BrigadeStockKind.Finished));

        await _service.HandoverOperationToWarehouseAsync(_plan.Id, op3.Id, 4, "user", default);

        Assert.Equal(6, await GetStockAsync(_brigade3.Id, BrigadeStockKind.Finished));

        _warehouse.Verify(w => w.ReceiveAsync(
            _part.Id,
            4,
            It.IsAny<string>(),
            "user",
            It.IsAny<CancellationToken>(),
            ReceiptSource.FromPlan,
            _plan.Id,
            It.IsAny<string?>(),
            It.IsAny<DateTime?>()), Times.Once);

        var handover = await _context.BrigadeTransfers
            .FirstAsync(t => t.PlannedOperationId == op3.Id
                             && t.Kind == BrigadeTransferKind.ToFinishedGoods);

        Assert.Equal(4, handover.Quantity);
        Assert.False(handover.IsReversed);
    }

    [Fact]
    public async Task Production_WithoutInputStock_IsRejected()
    {
        await StartPlanAsync();
        var op2 = await GetOperationAsync(2);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.AddProgressAsync(_plan.Id, op2.Id, 1, 1m, DateTime.Today, null, "user", default));

        Assert.Contains("недостаточно", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ProgressUpdate_MovesStock_AndWritesAudit()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 10, 5m, DateTime.Today, null, "user", default);

        var entry = await _context.OperationProgressEntries
            .FirstAsync(e => e.PlannedOperationId == op1.Id);

        await _service.UpdateProgressAsync(
            _plan.Id, op1.Id, entry.Id, 4, 2m, DateTime.Today, "уточнение", "правка", "user", default);

        Assert.Equal(4, await GetStockAsync(_brigade2.Id, BrigadeStockKind.SemiFinished));

        var audit = await _context.OperationProgressAudits
            .Where(a => a.PlannedOperationId == op1.Id && a.Action == ProgressAuditAction.Updated)
            .SingleAsync();

        Assert.Equal(10, audit.OldQuantity);
        Assert.Equal(4, audit.NewQuantity);
        Assert.Equal("правка", audit.Reason);
    }

    [Fact]
    public async Task ProgressDelete_ReversesStock_AndWritesAudit()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 10, 5m, DateTime.Today, null, "user", default);

        var entry = await _context.OperationProgressEntries
            .FirstAsync(e => e.PlannedOperationId == op1.Id);

        await _service.DeleteProgressAsync(_plan.Id, op1.Id, entry.Id, "ошибка", "user", default);

        Assert.Equal(0, await GetStockAsync(_brigade2.Id, BrigadeStockKind.SemiFinished));

        var operation = await GetOperationAsync(1);
        Assert.Equal(0, operation.ActualQuantity ?? 0);

        var audit = await _context.OperationProgressAudits
            .Where(a => a.PlannedOperationId == op1.Id && a.Action == ProgressAuditAction.Deleted)
            .SingleAsync();

        Assert.Equal(10, audit.OldQuantity);
        Assert.Equal(0, audit.NewQuantity);
    }

    [Fact]
    public async Task ProgressUpdate_AfterHandover_IsRejected()
    {
        await StartPlanAsync();
        var op3 = await GetOperationAsync(3);
        var op2 = await GetOperationAsync(2);
        var op1 = await GetOperationAsync(1);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 10, 5m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op2.Id, 10, 10m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op3.Id, 10, 20m, DateTime.Today, null, "user", default);
        await _service.HandoverOperationToWarehouseAsync(_plan.Id, op3.Id, 10, "user", default);

        var entry = await _context.OperationProgressEntries
            .FirstAsync(e => e.PlannedOperationId == op3.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateProgressAsync(
                _plan.Id, op3.Id, entry.Id, 5, 10m, DateTime.Today, null, null, "user", default));

        Assert.Contains("сдан", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SkipOperation_MovesInputStockToNextBrigade()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);
        var op2 = await GetOperationAsync(2);
        var op3 = await GetOperationAsync(3);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 10, 5m, DateTime.Today, null, "user", default);
        Assert.Equal(10, await GetStockAsync(_brigade2.Id, BrigadeStockKind.SemiFinished));

        // Пропускаем операцию 2 — полуфабрикаты уходят на склад бригады 3.
        await _service.SkipOperationAsync(_plan.Id, op2.Id, "нет оборудования", "user", default);

        Assert.Equal(0, await GetStockAsync(_brigade2.Id, BrigadeStockKind.SemiFinished));
        Assert.Equal(10, await GetStockAsync(_brigade3.Id, BrigadeStockKind.SemiFinished));

        var transfer = await _context.BrigadeTransfers
            .FirstAsync(t => t.PlannedOperationId == op2.Id && !t.IsReversed);
        Assert.Equal(BrigadeTransferKind.ToNextBrigade, transfer.Kind);
        Assert.Equal(10, transfer.Quantity);
        Assert.Contains("нет оборудования", transfer.Notes);

        // Финальная операция может работать с переданным входом.
        await _service.AddProgressAsync(_plan.Id, op3.Id, 10, 20m, DateTime.Today, null, "user", default);
        Assert.Equal(0, await GetStockAsync(_brigade3.Id, BrigadeStockKind.SemiFinished));
        Assert.Equal(10, await GetStockAsync(_brigade3.Id, BrigadeStockKind.Finished));
    }

    [Fact]
    public async Task SkipOperation_WithProgress_IsRejected()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 5, 2.5m, DateTime.Today, null, "user", default);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.SkipOperationAsync(_plan.Id, op1.Id, "передумали", "user", default));

        Assert.Contains("выработкой", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReturnFromFinishedGoods_RestoresBrigadeStock_AndAllowsProgressUpdate()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);
        var op2 = await GetOperationAsync(2);
        var op3 = await GetOperationAsync(3);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 10, 5m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op2.Id, 10, 10m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op3.Id, 10, 20m, DateTime.Today, null, "user", default);
        await _service.HandoverOperationToWarehouseAsync(_plan.Id, op3.Id, 10, "user", default);

        Assert.Equal(0, await GetStockAsync(_brigade3.Id, BrigadeStockKind.Finished));

        // Со склада ГП деталь отгружается обратно в производство.
        await _service.ReturnFromFinishedGoodsAsync(
            _plan.Id, op3.Id, 10, "user", "брак обнаружен на складе", default);

        Assert.Equal(10, await GetStockAsync(_brigade3.Id, BrigadeStockKind.Finished));

        _warehouse.Verify(w => w.ShipWithoutPositionAsync(
            _part.Id,
            10,
            It.IsAny<string>(),
            "user",
            It.IsAny<CancellationToken>()), Times.Once);

        var returnTransfer = await _context.BrigadeTransfers
            .FirstAsync(t => t.PlannedOperationId == op3.Id
                             && t.Kind == BrigadeTransferKind.ReturnFromFinishedGoods);
        Assert.Equal(10, returnTransfer.Quantity);

        // После возврата правка выработки снова разрешена: 10 → 6.
        var entry = await _context.OperationProgressEntries
            .FirstAsync(e => e.PlannedOperationId == op3.Id);

        await _service.UpdateProgressAsync(
            _plan.Id, op3.Id, entry.Id, 6, 12m, DateTime.Today, null, "уточнение", "user", default);

        Assert.Equal(6, await GetStockAsync(_brigade3.Id, BrigadeStockKind.Finished));
        Assert.Equal(4, await GetStockAsync(_brigade3.Id, BrigadeStockKind.SemiFinished));
    }

    [Fact]
    public async Task ReturnFromFinishedGoods_MoreThanHanded_IsRejected()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);
        var op2 = await GetOperationAsync(2);
        var op3 = await GetOperationAsync(3);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 10, 5m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op2.Id, 10, 10m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op3.Id, 10, 20m, DateTime.Today, null, "user", default);
        await _service.HandoverOperationToWarehouseAsync(_plan.Id, op3.Id, 4, "user", default);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.ReturnFromFinishedGoodsAsync(_plan.Id, op3.Id, 5, "user", null, default));

        Assert.Contains("больше, чем сдано", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CloseAsync_ReturnsSummary()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);
        var op2 = await GetOperationAsync(2);
        var op3 = await GetOperationAsync(3);

        // Выпускаем только половину.
        await _service.AddProgressAsync(_plan.Id, op1.Id, 5, 2.5m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op2.Id, 5, 5m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op3.Id, 5, 10m, DateTime.Today, null, "user", default);

        var summary = await _service.CloseAsync(_plan.Id, allowIncomplete: true, default);

        Assert.Equal(1, summary.ItemsTotal);
        Assert.Equal(0, summary.ItemsComplete);
        Assert.Equal(1, summary.ItemsIncomplete);
        Assert.Equal(15, summary.RemainingProduction);   // 20 план, выпущено 5
        Assert.Equal(20, summary.RemainingHandover);     // на склад не сдано
    }

    [Fact]
    public async Task CreateRemainingPlan_CopiesIncompletePositions()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);
        var op2 = await GetOperationAsync(2);
        var op3 = await GetOperationAsync(3);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 8, 4m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op2.Id, 8, 8m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op3.Id, 8, 16m, DateTime.Today, null, "user", default);

        var remaining = await _service.CreateRemainingPlanAsync(
            _plan.Id, DateTime.Today.AddDays(7), DateTime.Today.AddDays(13),
            true, "user", default);

        var item = remaining.Items.Single();
        Assert.Equal(12, item.Quantity);                      // 20 план, выпущено 8 → остаток 12
        Assert.Equal(_part.Id, item.PartId);
        // В тестовом плане позиция без привязки к комплектации — null наследуется.
        Assert.Null(item.ComplectationNumber);
        Assert.Equal(2, item.Priority);                       // приоритет сохранён
        Assert.True(remaining.Notes!.Contains("Перебалансировка"));
    }

    [Fact]
    public async Task CreateRemainingPlan_WhenEverythingProduced_Throws()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);
        var op2 = await GetOperationAsync(2);
        var op3 = await GetOperationAsync(3);

        // Полный выпуск: план позиции — 20 шт.
        await _service.AddProgressAsync(_plan.Id, op1.Id, 20, 10m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op2.Id, 20, 20m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op3.Id, 20, 40m, DateTime.Today, null, "user", default);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateRemainingPlanAsync(
                _plan.Id, DateTime.Today.AddDays(7), DateTime.Today.AddDays(13),
                true, "user", default));

        Assert.Contains("переносить нечего", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BrigadePlan_SortsOperationsByPriority()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);
        var op2 = await GetOperationAsync(2);

        // Две позиции на Лазерной нет — для проверки сортировки берём Штамповку,
        // у которой в плане одна позиция Т-Вал и одна Т-Плита. Зададим приоритеты.
        var planDto = await _service.GetByIdAsync(_plan.Id, default);
        var items = planDto.Items.Single();

        await _service.AddProgressAsync(_plan.Id, op1.Id, 10, 5m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op2.Id, 6, 6m, DateTime.Today, null, "user", default);

        // Т-Вал: приоритет 1 (срочно), осталось 4 шт → операция ещё не выполнена.
        var itemEntity = await _context.ProductionPlanItems
            .FirstAsync(i => i.ProductionPlanId == _plan.Id && i.PartId == _part.Id);
        itemEntity.Priority = 1;
        await _context.SaveChangesAsync();

        var stockService = new BrigadeStockService(
            new BrigadeWarehouseRepository(_context),
            new BrigadeTransferRepository(_context),
            _warehouse.Object,
            new DbTransactionRunner(_context),
            NullLogger<BrigadeStockService>.Instance);

        var planService = new BrigadePlanService(
            new BrigadeRepository(_context),
            new ProductionPlanRepository(_context),
            stockService,
            new BrigadeTransferRepository(_context),
            new OperationProgressAuditRepository(_context),
            NullLogger<BrigadePlanService>.Instance);

        var brigadePlan = await planService.GetBrigadePlanAsync(
            _brigade2.Id, DateTime.Today, DateTime.Today.AddDays(7), true, default);

        var operation = brigadePlan.Operations.Single(o => o.PartId == _part.Id);
        Assert.Equal(1, operation.Priority);
        Assert.Equal(14, operation.RemainingQuantity);        // 20 план, выпущено 6
    }

    [Fact]
    public async Task BrigadePlan_ShowsOperationsStockAndAudit()
    {
        await StartPlanAsync();
        var op1 = await GetOperationAsync(1);
        var op2 = await GetOperationAsync(2);

        await _service.AddProgressAsync(_plan.Id, op1.Id, 10, 5m, DateTime.Today, null, "user", default);
        await _service.AddProgressAsync(_plan.Id, op2.Id, 4, 4m, DateTime.Today, null, "user", default);

        var stockService = new BrigadeStockService(
            new BrigadeWarehouseRepository(_context),
            new BrigadeTransferRepository(_context),
            _warehouse.Object,
            new DbTransactionRunner(_context),
            NullLogger<BrigadeStockService>.Instance);

        var planService = new BrigadePlanService(
            new BrigadeRepository(_context),
            new ProductionPlanRepository(_context),
            stockService,
            new BrigadeTransferRepository(_context),
            new OperationProgressAuditRepository(_context),
            NullLogger<BrigadePlanService>.Instance);

        var brigadePlan = await planService.GetBrigadePlanAsync(
            _brigade2.Id, DateTime.Today, DateTime.Today.AddDays(7), true, default);

        var operation = brigadePlan.Operations.Single();
        Assert.Equal(6, operation.AvailableInput);
        Assert.Equal(4, operation.ActualQuantity);
        Assert.Equal(1, operation.Audit.Count(a => a.ActionCode == (int)ProgressAuditAction.Created));
        Assert.Equal(6, brigadePlan.Stock.Single(s => s.KindCode == (int)BrigadeStockKind.SemiFinished).Quantity);

        var list = await planService.GetBrigadesAsync(
            DateTime.Today, DateTime.Today.AddDays(7), default);
        var brigade2 = list.Single(b => b.BrigadeId == _brigade2.Id);
        Assert.Equal(1, brigade2.OperationsCount);
        Assert.Equal(1, brigade2.InProgressCount);
        Assert.Equal(6, brigade2.StockQuantity);
    }
}
