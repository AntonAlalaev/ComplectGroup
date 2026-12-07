using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Services;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Data;
using ComplectGroup.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ComplectGroup.Tests.Services;

/// <summary>
/// Тесты формы балансировки: строки, дефицит, нормы, фонд и создание плана.
/// Используется SQLite in-memory.
/// </summary>
public class BalancingServiceTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private BalancingService _service = null!;
    private Chapter _chapter = null!;
    private Brigade _brigade = null!;
    private OperationType _operationType = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        await _context.Database.EnsureCreatedAsync();

        _chapter = new Chapter { Name = "Каркас" };
        var group = new OperationGroup { Name = "Сварка" };
        _brigade = new Brigade
        {
            Name = "Сварочная",
            Headcount = 2,
            ShiftMinutes = 480,
            ShiftsPerDay = 1,
            WorkingDaysPerWeek = 5,
            OperationGroup = group
        };
        _operationType = new OperationType
        {
            Code = "WELD",
            Name = "Сварка",
            OperationGroup = group
        };

        _context.AddRange(_chapter, group, _brigade, _operationType);
        await _context.SaveChangesAsync();

        _service = BuildService();
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private BalancingService BuildService()
    {
        return new BalancingService(
            new ComplectationRepository(_context),
            new ShippingTransactionRepository(_context),
            new WarehouseItemRepository(_context),
            new PartOperationRepository(_context),
            new AssemblyRepository(_context),
            new ProductionPlanRepository(_context),
            new OperationGroupRepository(_context),
            new BrigadeRepository(_context),
            NullLogger<BalancingService>.Instance);
    }

    private async Task<Part> CreatePartAsync(string name, decimal normHours = 0.5m)
    {
        var part = new Part { Name = name, Chapter = _chapter };
        _context.Parts.Add(part);
        await _context.SaveChangesAsync();

        _context.PartOperations.Add(new PartOperation
        {
            PartId = part.Id,
            BrigadeId = _brigade.Id,
            OperationTypeId = _operationType.Id,
            SequenceNumber = 1,
            PlannedLaborHours = normHours,
            IsActive = true
        });
        await _context.SaveChangesAsync();

        return part;
    }

    private async Task<Complectation> CreateComplectationAsync(
        string number,
        DateOnly shippingDate,
        params (Part Part, int Quantity)[] positions)
    {
        var complectation = new Complectation
        {
            Number = number,
            ShippingDate = shippingDate,
            Customer = "Заказчик",
            Status = ComplectationStatus.Draft
        };

        foreach (var (part, quantity) in positions)
        {
            complectation.Positions.Add(new Position
            {
                PartId = part.Id,
                Quantity = quantity
            });
        }

        _context.Complectations.Add(complectation);
        await _context.SaveChangesAsync();

        return complectation;
    }

    private async Task SetWarehouseAsync(Part part, int quantity)
    {
        _context.WarehouseItems.Add(new WarehouseItem
        {
            PartId = part.Id,
            Part = part,
            AvailableQuantity = quantity,
            LastModifiedDate = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
    }

    private static BalanceFilterDto Filter(DateTime start, DateTime end) => new()
    {
        PlanPeriodStart = start,
        PlanPeriodEnd = end
    };

    [Fact]
    public async Task Build_ComputesDeficitAndAllocatesStockByShippingDate()
    {
        var part = await CreatePartAsync("Стойка", 0.5m);
        await CreateComplectationAsync("A-1", new DateOnly(2026, 12, 10), (part, 5));
        await CreateComplectationAsync("A-2", new DateOnly(2026, 12, 12), (part, 7));
        await SetWarehouseAsync(part, 6);

        var start = new DateTime(2026, 12, 7);
        var result = await _service.BuildAsync(Filter(start, start.AddDays(6)), default);

        Assert.Equal(2, result.Rows.Count);
        Assert.All(result.Rows, r =>
        {
            Assert.Equal(12, r.TotalDemand);
            Assert.Equal(6, r.WarehouseQuantity);
            Assert.Equal(6, r.TotalDeficit);
        });

        // Ранняя отгрузка покрывается складом полностью, поздняя — частично.
        var first = result.Rows.Single(r => r.ComplectationNumber == "A-1");
        var second = result.Rows.Single(r => r.ComplectationNumber == "A-2");
        Assert.Equal(0, first.RowDeficit);
        Assert.Equal(6, second.RowDeficit);
        Assert.Equal(6, result.Rows.Sum(r => r.RowDeficit));

        // Норма 0,5 н/ч = 30 минут.
        Assert.Equal(0.5m, first.TotalNormHours);
        Assert.Equal(30m, first.TotalNormHours * 60);
        Assert.Equal(0.5m, first.NormHoursByColumn.Values.Single());
    }

    [Fact]
    public async Task Build_ExcludesFullyShippedAndIgnoredComplectations()
    {
        var part = await CreatePartAsync("Полка");
        await CreateComplectationAsync("B-1", new DateOnly(2026, 12, 10), (part, 3));

        var ignored = await CreateComplectationAsync("B-2", new DateOnly(2026, 12, 11), (part, 3));
        ignored.IsIgnored = true;

        var shipped = await CreateComplectationAsync("B-3", new DateOnly(2026, 12, 12), (part, 3));
        shipped.Status = ComplectationStatus.FullyShipped;

        await _context.SaveChangesAsync();

        var start = new DateTime(2026, 12, 7);
        var result = await _service.BuildAsync(Filter(start, start.AddDays(6)), default);

        var row = Assert.Single(result.Rows);
        Assert.Equal("B-1", row.ComplectationNumber);
        Assert.Single(result.Complectations);
    }

    [Fact]
    public async Task Build_AggregatesPositionsOfSamePartWithinComplectation()
    {
        var part = await CreatePartAsync("Уголок");
        await CreateComplectationAsync("C-1", new DateOnly(2026, 12, 10), (part, 2), (part, 3));

        var start = new DateTime(2026, 12, 7);
        var result = await _service.BuildAsync(Filter(start, start.AddDays(6)), default);

        var row = Assert.Single(result.Rows);
        Assert.Equal(5, row.RemainingQuantity);
        Assert.Equal(2, row.SourcePositionIds.Count);
    }

    [Fact]
    public async Task Build_TakesRemainderAfterShipments()
    {
        var part = await CreatePartAsync("Кронштейн");
        var complectation = await CreateComplectationAsync(
            "D-1", new DateOnly(2026, 12, 10), (part, 10));

        var position = complectation.Positions.Single();
        _context.ShippingTransactions.Add(new ShippingTransaction
        {
            PartId = part.Id,
            Part = part,
            PositionId = position.Id,
            Quantity = 4,
            ShippingDate = DateTime.Today,
            UserId = "user"
        });
        await _context.SaveChangesAsync();

        var start = new DateTime(2026, 12, 7);
        var result = await _service.BuildAsync(Filter(start, start.AddDays(6)), default);

        var row = Assert.Single(result.Rows);
        Assert.Equal(6, row.RemainingQuantity);
    }

    [Fact]
    public async Task Build_OnlyDeficitFiltersRows()
    {
        var part = await CreatePartAsync("Балка");
        await CreateComplectationAsync("E-1", new DateOnly(2026, 12, 10), (part, 2));
        await CreateComplectationAsync("E-2", new DateOnly(2026, 12, 12), (part, 8));
        await SetWarehouseAsync(part, 2);

        var start = new DateTime(2026, 12, 7);
        var filter = Filter(start, start.AddDays(6));
        filter.OnlyDeficit = true;

        var result = await _service.BuildAsync(filter, default);

        var row = Assert.Single(result.Rows);
        Assert.Equal("E-2", row.ComplectationNumber);
        Assert.True(row.RowDeficit > 0);
    }

    [Fact]
    public async Task Build_ComputesBrigadeFundForPlanPeriod()
    {
        var part = await CreatePartAsync("Рама");
        await CreateComplectationAsync("F-1", new DateOnly(2026, 12, 10), (part, 1));

        // 07.12.2026 — понедельник, 13.12 — воскресенье: 5 рабочих дней.
        var start = new DateTime(2026, 12, 7);
        var result = await _service.BuildAsync(Filter(start, start.AddDays(6)), default);

        var column = Assert.Single(Assert.Single(result.Groups).Columns);
        Assert.Equal(5, result.WorkingDays);
        Assert.Equal(4800m, column.FundMinutes); // 480 × 1 смена × 5 дней × 2 человека
    }

    [Fact]
    public async Task Build_FiltersByChapter()
    {
        var part = await CreatePartAsync("Деталь каркаса");
        var otherChapter = new Chapter { Name = "Покраска" };
        _context.Chapters.Add(otherChapter);
        await _context.SaveChangesAsync();

        var otherPart = new Part { Name = "Деталь покраски", Chapter = otherChapter };
        _context.Parts.Add(otherPart);
        await _context.SaveChangesAsync();

        await CreateComplectationAsync("G-1", new DateOnly(2026, 12, 10), (part, 1), (otherPart, 1));

        var start = new DateTime(2026, 12, 7);
        var filter = Filter(start, start.AddDays(6));
        filter.ChapterIds = new List<int> { _chapter.Id };

        var result = await _service.BuildAsync(filter, default);

        var row = Assert.Single(result.Rows);
        Assert.Equal("Деталь каркаса", row.PartName);
    }

    [Fact]
    public async Task CreatePlan_CreatesBalancedPlanWithLinksAndOperations()
    {
        var part = await CreatePartAsync("Стойка", 0.75m);
        var complectation = await CreateComplectationAsync(
            "H-1", new DateOnly(2026, 12, 10), (part, 10));

        var start = new DateTime(2026, 12, 7);
        var planId = await _service.CreatePlanAsync(new BalanceSaveRequest
        {
            PlanPeriodStart = start,
            PlanPeriodEnd = start.AddDays(6),
            Rows = new List<BalanceSaveRowDto>
            {
                new()
                {
                    ComplectationId = complectation.Id,
                    PartId = part.Id,
                    Quantity = 4,
                    ShipmentDate = complectation.ShippingDate
                }
            }
        }, default);

        var plan = await _context.ProductionPlans
            .Include(p => p.Items)
                .ThenInclude(i => i.PlannedOperations)
            .SingleAsync(p => p.Id == planId);

        Assert.Equal(ProductionPlanKind.Balanced, plan.Kind);
        Assert.Equal(ProductionPlanStatus.Draft, plan.Status);

        var item = Assert.Single(plan.Items);
        Assert.Equal(4, item.Quantity);
        Assert.Equal(complectation.Id, item.ComplectationId);
        Assert.NotNull(item.ShipmentDate);
        Assert.Equal(complectation.ShippingDate, item.ShipmentDate!.Value);

        var operation = Assert.Single(item.PlannedOperations);
        Assert.Equal(4, operation.PlannedQuantity);
        Assert.Equal(3m, operation.PlannedHours); // 4 × 0,75
    }

    [Fact]
    public async Task CreatePlan_MergesDuplicateRows()
    {
        var part = await CreatePartAsync("Полка");
        var complectation = await CreateComplectationAsync(
            "I-1", new DateOnly(2026, 12, 10), (part, 10));

        var start = new DateTime(2026, 12, 7);
        var planId = await _service.CreatePlanAsync(new BalanceSaveRequest
        {
            PlanPeriodStart = start,
            PlanPeriodEnd = start.AddDays(6),
            Rows = new List<BalanceSaveRowDto>
            {
                new() { ComplectationId = complectation.Id, PartId = part.Id, Quantity = 2 },
                new() { ComplectationId = complectation.Id, PartId = part.Id, Quantity = 3 }
            }
        }, default);

        var item = await _context.ProductionPlanItems.SingleAsync(i => i.ProductionPlanId == planId);
        Assert.Equal(5, item.Quantity);
    }

    [Fact]
    public async Task CreatePlan_WithoutRowsThrows()
    {
        var start = new DateTime(2026, 12, 7);

        await Assert.ThrowsAsync<ArgumentException>(() => _service.CreatePlanAsync(new BalanceSaveRequest
        {
            PlanPeriodStart = start,
            PlanPeriodEnd = start.AddDays(6),
            Rows = new List<BalanceSaveRowDto>()
        }, default));
    }

    [Fact]
    public async Task CreatePlan_RejectsOverlappingActivePlan()
    {
        var part = await CreatePartAsync("Балка");
        var complectation = await CreateComplectationAsync(
            "J-1", new DateOnly(2026, 12, 10), (part, 10));

        var start = new DateTime(2026, 12, 7);
        _context.ProductionPlans.Add(new ProductionPlan
        {
            PeriodStart = start,
            PeriodEnd = start.AddDays(6),
            Status = ProductionPlanStatus.Approved
        });
        await _context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreatePlanAsync(new BalanceSaveRequest
        {
            PlanPeriodStart = start,
            PlanPeriodEnd = start.AddDays(6),
            Rows = new List<BalanceSaveRowDto>
            {
                new() { ComplectationId = complectation.Id, PartId = part.Id, Quantity = 1 }
            }
        }, default));
    }
}
