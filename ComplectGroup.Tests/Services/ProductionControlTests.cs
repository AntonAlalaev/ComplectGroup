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
/// Дашборд начальника производства: прогресс в разрезе комплектаций.
/// </summary>
public class ProductionControlTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private ProductionControlService _service = null!;
    private Part _part = null!;
    private Complectation _complectation = null!;
    private int _planId;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        await _context.Database.EnsureCreatedAsync();

        var chapter = new Chapter { Name = "Рама" };
        _part = new Part { Name = "Балка контрольная", Chapter = chapter };
        var brigade = new Brigade { Name = "Бригада контроля" };
        var operationType = new OperationType { Code = "TEST", Name = "Контрольная" };

        _context.AddRange(chapter, _part, brigade, operationType);
        await _context.SaveChangesAsync();

        _context.PartOperations.Add(new PartOperation
        {
            PartId = _part.Id,
            BrigadeId = brigade.Id,
            OperationTypeId = operationType.Id,
            SequenceNumber = 1,
            PlannedLaborHours = 0.5m,
            IsActive = true
        });
        await _context.SaveChangesAsync();

        // Комплектация с одной позицией: 10 шт, отгрузка через 5 дней.
        _complectation = new Complectation
        {
            Number = "PC-001",
            Customer = "Контрольный заказчик",
            ShippingDate = DateOnly.FromDateTime(DateTime.Today.AddDays(5))
        };
        _context.Complectations.Add(_complectation);
        await _context.SaveChangesAsync();

        _context.Positions.Add(new Position
        {
            ComplectationId = _complectation.Id,
            PartId = _part.Id,
            Quantity = 10
        });
        await _context.SaveChangesAsync();

        var warehouse = new Mock<IWarehouseService>();

        var balancing = new BalancingService(
            new ComplectationRepository(_context),
            new ShippingTransactionRepository(_context),
            new WarehouseItemRepository(_context),
            new PartOperationRepository(_context),
            new AssemblyRepository(_context),
            new ProductionPlanRepository(_context),
            new OperationGroupRepository(_context),
            new BrigadeRepository(_context),
            NullLogger<BalancingService>.Instance);

        var planService = new ProductionPlanService(
            new ProductionPlanRepository(_context),
            new PartRepository(_context),
            new PartOperationRepository(_context),
            new ReceiptTransactionRepository(_context),
            warehouse.Object,
            new BrigadeStockService(
                new BrigadeWarehouseRepository(_context),
                new BrigadeTransferRepository(_context),
                warehouse.Object,
                new DbTransactionRunner(_context),
                NullLogger<BrigadeStockService>.Instance),
            new OperationProgressAuditRepository(_context),
            new DbTransactionRunner(_context),
            NullLogger<ProductionPlanService>.Instance);

        var created = await planService.CreateAsync(
            DateTime.Today, DateTime.Today.AddDays(6), null, true, default);
        _planId = created.Id;

        await planService.AddItemAsync(
            _planId, _part.Id, 10, null, default,
            complectationId: _complectation.Id,
            shipmentDate: _complectation.ShippingDate,
            priority: 1);

        // Выпускаем 4 шт по единственной операции.
        var op = await _context.PlannedOperations
            .Include(o => o.PartOperation)
            .FirstAsync(o => o.ProductionPlanItem.ProductionPlanId == _planId);
        await planService.ApproveAsync(_planId, default);
        await planService.StartAsync(_planId, default);
        await planService.AddProgressAsync(
            _planId, op.Id, 4, 2m, DateTime.Today, null, "user", default);

        _service = new ProductionControlService(
            balancing,
            planService,
            new ComplectationRepository(_context),
            NullLogger<ProductionControlService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Overview_ShowsComplectationProgress()
    {
        var overview = await _service.GetOverviewAsync(default);

        var row = overview.Complectations.Single(c => c.ComplectationId == _complectation.Id);

        Assert.Equal("PC-001", row.Number);
        Assert.Equal("Контрольный заказчик", row.Customer);
        Assert.Equal(5, row.DaysLeft);
        Assert.Equal(1, row.PositionsTotal);

        // Потребность к отгрузке: 10 шт (отгрузок не было).
        Assert.Equal(10, row.DemandRemaining);
        Assert.Equal(0, row.ShippedTotal);

        // В планах 10, выпущено 4, дефицит планом покрыт.
        Assert.Equal(10, row.PlannedTotal);
        Assert.Equal(4, row.ProducedTotal);
        Assert.Equal(0, row.UncoveredTotal);
        Assert.Equal(1, row.PositionsReady);
        Assert.Equal(0, row.PositionsDeficit);

        // План выпущен не полностью → статус «В производстве».
        Assert.Equal("InProgress", row.Status);
    }

    [Fact]
    public async Task Overview_OverdueComplectation_IsMarkedAsOverdue()
    {
        // Отодвигаем дату отгрузки в прошлое.
        var complectation = await _context.Complectations
            .FirstAsync(c => c.Id == _complectation.Id);
        complectation.ShippingDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-2));
        await _context.SaveChangesAsync();

        var overview = await _service.GetOverviewAsync(default);
        var row = overview.Complectations.Single(c => c.ComplectationId == _complectation.Id);

        Assert.Equal("Overdue", row.Status);
        Assert.Equal(-2, row.DaysLeft);
        Assert.True(overview.Complectations.First().Status == "Overdue"); // сверху списка
    }
}
