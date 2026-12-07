using ComplectGroup.Application.Interfaces;
using ComplectGroup.Application.Services;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Infrastructure.Data;
using ComplectGroup.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ComplectGroup.Tests.Services;

/// <summary>
/// Приёмка деталей на склад без плана и без маршрута
/// (закупка у сторонних поставщиков, ввод остатков).
/// </summary>
public class WarehousePurchaseTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private WarehouseService _service = null!;
    private IWarehouseItemRepository _warehouseRepo = null!;
    private IReceiptTransactionRepository _receiptRepo = null!;
    private Part _part = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        await _context.Database.EnsureCreatedAsync();

        var chapter = new Chapter { Name = "Метизы" };
        _part = new Part { Name = "Болт М12 (закупка)", Chapter = chapter };

        // Деталь без маршрута и без бригады — просто номенклатура.
        _context.AddRange(chapter, _part);
        await _context.SaveChangesAsync();

        _warehouseRepo = new WarehouseItemRepository(_context);
        _receiptRepo = new ReceiptTransactionRepository(_context);

        _service = new WarehouseService(
            _warehouseRepo,
            _receiptRepo,
            new ShippingTransactionRepository(_context),
            new PositionShipmentRepository(_context),
            new PartRepository(_context),
            new PositionRepository(_context),
            new ComplectationRepository(_context),
            null!,
            NullLogger<WarehouseService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ReceivePurchase_WithoutPlanAndRoute_CreatesWarehousePosition()
    {
        var result = await _service.ReceiveAsync(
            _part.Id, 50, "закупка у поставщика", "user", default,
            ReceiptSource.Purchase, productionPlanId: null,
            supplier: "ООО МеталлПрофиль", receiptDate: new DateTime(2026, 12, 1, 10, 0, 0));

        // Позиция склада создана с нуля.
        var item = await _warehouseRepo.GetByPartIdAsync(_part.Id, default);
        Assert.NotNull(item);
        Assert.Equal(50, item!.AvailableQuantity);

        // Транзакция приёмки без плана.
        var receipts = await _receiptRepo.GetByPartIdAsync(_part.Id, default);
        var receipt = receipts.Single();
        Assert.Equal(ReceiptSource.Purchase, receipt.Source);
        Assert.Null(receipt.ProductionPlanId);
        Assert.Equal("ООО МеталлПрофиль", receipt.Supplier);
        Assert.Equal(new DateTime(2026, 12, 1, 10, 0, 0), receipt.ReceiptDate);

        Assert.Equal(ReceiptSource.Purchase, result.Source);
        Assert.Equal("ООО МеталлПрофиль", result.Supplier);
    }

    [Fact]
    public async Task ReceivePurchase_Twice_AccumulatesQuantity()
    {
        await _service.ReceiveAsync(_part.Id, 30, "партия 1", "user", default);
        await _service.ReceiveAsync(_part.Id, 20, "партия 2", "user", default,
            supplier: "ООО Метизы");

        var item = await _warehouseRepo.GetByPartIdAsync(_part.Id, default);
        Assert.Equal(50, item!.AvailableQuantity);

        var receipts = await _receiptRepo.GetByPartIdAsync(_part.Id, default);
        Assert.Equal(2, receipts.Count);
        Assert.Equal("ООО Метизы", receipts.Single(r => r.Quantity == 20).Supplier);
        Assert.Null(receipts.Single(r => r.Quantity == 30).Supplier);
    }

    [Fact]
    public async Task ReceivePurchase_WithoutSupplier_SupplierIsNull()
    {
        await _service.ReceiveAsync(_part.Id, 10, "ввод остатков", "user", default);

        var receipts = await _receiptRepo.GetByPartIdAsync(_part.Id, default);
        Assert.Null(receipts.Single().Supplier);
    }
}
