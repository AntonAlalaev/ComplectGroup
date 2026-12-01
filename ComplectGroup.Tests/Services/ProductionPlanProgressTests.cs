using ComplectGroup.Application.DTOs;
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
/// Интеграционные тесты прогресса производства и сдачи на склад
/// с реальными репозиториями на SQLite in-memory.
/// </summary>
public class ProductionPlanProgressTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private Mock<IWarehouseService> _warehouse = null!;
    private ProductionPlanService _service = null!;
    private Part _part = null!;
    private ProductionPlanDto? _plan;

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
        var part = new Part { Name = "Деталь", Chapter = chapter };
        var brigade = new Brigade { Name = "Бригада" };
        var operationType = new OperationType { Code = "CUT", Name = "Резка" };

        _context.AddRange(chapter, part, brigade, operationType);
        await _context.SaveChangesAsync();

        _context.PartOperations.Add(new PartOperation
        {
            PartId = part.Id,
            BrigadeId = brigade.Id,
            OperationTypeId = operationType.Id,
            SequenceNumber = 1,
            PlannedLaborHours = 0.5m,
            IsActive = true
        });
        await _context.SaveChangesAsync();

        _part = part;
        _warehouse = new Mock<IWarehouseService>();

        _service = new ProductionPlanService(
            new ProductionPlanRepository(_context),
            new PartRepository(_context),
            new PartOperationRepository(_context),
            new ReceiptTransactionRepository(_context),
            _warehouse.Object,
            NullLogger<ProductionPlanService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private async Task<ProductionPlanDto> CreatePlanWithItemAsync(int quantity)
    {
        _plan = await _service.CreateAsync(DateTime.Today, DateTime.Today.AddDays(7), null, true, default);
        return await _service.AddItemAsync(_plan.Id, _part.Id, quantity, null, default);
    }

    [Fact]
    public async Task AddProgress_AccumulatesQuantityAndHours_AndCompletesAtPlan()
    {
        var plan = await CreatePlanWithItemAsync(10);
        var operation = plan.Items.Single().PlannedOperations.Single();

        Assert.Equal(10, operation.PlannedQuantity);
        Assert.Equal(5m, operation.PlannedHours);

        await _service.ApproveAsync(plan.Id, default);
        await _service.StartAsync(plan.Id, default);

        // Первая итерация: 3 шт / 1.5 ч
        await _service.AddProgressAsync(plan.Id, operation.Id, 3, 1.5m, DateTime.Today, "смена 1", "user", default);

        var mid = await _service.GetByIdAsync(plan.Id, default);
        var midOp = mid.Items.Single().PlannedOperations.Single();
        Assert.Equal(3, midOp.ActualQuantity);
        Assert.Equal(1.5m, midOp.ActualHours);
        Assert.Equal((int)PlannedOperationStatus.InProgress, midOp.StatusCode);
        Assert.Single(midOp.ProgressEntries);

        // Вторая итерация: +7 шт / +3.5 ч — план выполнен
        await _service.AddProgressAsync(plan.Id, midOp.Id, 7, 3.5m, DateTime.Today, "смена 2", "user", default);

        var done = await _service.GetByIdAsync(plan.Id, default);
        var doneOp = done.Items.Single().PlannedOperations.Single();
        Assert.Equal(10, doneOp.ActualQuantity);
        Assert.Equal(5m, doneOp.ActualHours);
        Assert.Equal((int)PlannedOperationStatus.Completed, doneOp.StatusCode);
        Assert.Equal(2, doneOp.ProgressEntries.Count);
        Assert.Equal(10, done.Items.Single().ProducedQuantity);
    }

    [Fact]
    public async Task AddProgress_WithOnlyHours_IsAllowed()
    {
        var plan = await CreatePlanWithItemAsync(10);
        var operation = plan.Items.Single().PlannedOperations.Single();
        await _service.ApproveAsync(plan.Id, default);
        await _service.StartAsync(plan.Id, default);

        await _service.AddProgressAsync(plan.Id, operation.Id, 0, 2.25m, DateTime.Today, null, "user", default);

        var updated = await _service.GetByIdAsync(plan.Id, default);
        var op = updated.Items.Single().PlannedOperations.Single();
        Assert.Equal(0, op.ActualQuantity);
        Assert.Equal(2.25m, op.ActualHours);
        Assert.Equal((int)PlannedOperationStatus.InProgress, op.StatusCode);
    }

    [Fact]
    public async Task Handover_PassesQuantityToWarehouseWithPlanSource()
    {
        var plan = await CreatePlanWithItemAsync(10);
        var operation = plan.Items.Single().PlannedOperations.Single();
        await _service.ApproveAsync(plan.Id, default);
        await _service.StartAsync(plan.Id, default);
        await _service.AddProgressAsync(plan.Id, operation.Id, 10, 5m, DateTime.Today, null, "user", default);

        var current = await _service.GetByIdAsync(plan.Id, default);
        var item = current.Items.Single();

        await _service.HandoverToWarehouseAsync(plan.Id, item.Id, 10, "user", default);

        _warehouse.Verify(w => w.ReceiveAsync(
            _part.Id,
            10,
            It.IsAny<string>(),
            "user",
            It.IsAny<CancellationToken>(),
            ReceiptSource.FromPlan,
            plan.Id), Times.Once);
    }

    [Fact]
    public async Task Handover_WithoutProducedQuantity_IsAllowed()
    {
        var plan = await CreatePlanWithItemAsync(10);
        await _service.ApproveAsync(plan.Id, default);
        await _service.StartAsync(plan.Id, default);

        var current = await _service.GetByIdAsync(plan.Id, default);
        var item = current.Items.Single();

        await _service.HandoverToWarehouseAsync(plan.Id, item.Id, 5, "user", default);

        _warehouse.Verify(w => w.ReceiveAsync(
            _part.Id,
            5,
            It.IsAny<string>(),
            "user",
            It.IsAny<CancellationToken>(),
            ReceiptSource.FromPlan,
            plan.Id), Times.Once);
    }

    [Fact]
    public async Task Handover_MoreThanPlan_IsAllowed()
    {
        var plan = await CreatePlanWithItemAsync(10);
        await _service.ApproveAsync(plan.Id, default);
        await _service.StartAsync(plan.Id, default);

        var current = await _service.GetByIdAsync(plan.Id, default);
        var item = current.Items.Single();

        // Сдача сверх плана разрешена (подтверждение выполняется в UI)
        await _service.HandoverToWarehouseAsync(plan.Id, item.Id, 15, "user", default);

        _warehouse.Verify(w => w.ReceiveAsync(
            _part.Id,
            15,
            It.IsAny<string>(),
            "user",
            It.IsAny<CancellationToken>(),
            ReceiptSource.FromPlan,
            plan.Id), Times.Once);
    }
}
