using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Services;
using ComplectGroup.Infrastructure.Data;
using ComplectGroup.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ComplectGroup.Tests.Services;

/// <summary>
/// Интеграционные тесты групп операций и связи с типами операций
/// с реальными репозиториями на SQLite in-memory.
/// </summary>
public class OperationGroupServiceTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private OperationGroupService _groupService = null!;
    private OperationTypeService _operationTypeService = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        await _context.Database.EnsureCreatedAsync();

        var groupRepository = new OperationGroupRepository(_context);
        _groupService = new OperationGroupService(groupRepository, NullLogger<OperationGroupService>.Instance);
        _operationTypeService = new OperationTypeService(
            new OperationTypeRepository(_context),
            groupRepository,
            NullLogger<OperationTypeService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task CreateGroup_And_AssignToOperationType()
    {
        var group = await _groupService.CreateAsync(
            new OperationGroupRequest { Name = "Заготовительные", Description = "Резка, гибка" },
            default);

        var operationType = await _operationTypeService.CreateAsync(
            new OperationTypeRequest { Code = "CUT", Name = "Резка", OperationGroupId = group.Id },
            default);

        Assert.Equal("Заготовительные", operationType.OperationGroupName);
        Assert.Equal(group.Id, operationType.OperationGroupId);

        var reloaded = await _operationTypeService.GetAllAsync(default);
        var stored = Assert.Single(reloaded);
        Assert.Equal("Заготовительные", stored.OperationGroupName);
    }

    [Fact]
    public async Task CreateGroup_RejectsDuplicateName()
    {
        await _groupService.CreateAsync(new OperationGroupRequest { Name = "Сборочные" }, default);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _groupService.CreateAsync(new OperationGroupRequest { Name = "  сборочные  " }, default));

        Assert.Contains("уже существует", exception.Message);
    }

    [Fact]
    public async Task DeleteGroup_DetachesOperationTypes()
    {
        var group = await _groupService.CreateAsync(new OperationGroupRequest { Name = "Отделочные" }, default);
        var operationType = await _operationTypeService.CreateAsync(
            new OperationTypeRequest { Code = "PAINT", Name = "Покраска", OperationGroupId = group.Id },
            default);

        await _groupService.DeleteAsync(group.Id, default);

        var stored = await _operationTypeService.GetByIdAsync(operationType.Id, default);
        Assert.Null(stored.OperationGroupId);
        Assert.Null(stored.OperationGroupName);
        Assert.Empty(await _groupService.GetAllAsync(default));
    }

    [Fact]
    public async Task OperationType_CanBeWithoutGroup()
    {
        var operationType = await _operationTypeService.CreateAsync(
            new OperationTypeRequest { Code = "PACK", Name = "Упаковка" },
            default);

        Assert.Null(operationType.OperationGroupId);
        Assert.Null(operationType.OperationGroupName);
    }

    [Fact]
    public async Task OperationType_RejectsUnknownGroup()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _operationTypeService.CreateAsync(
                new OperationTypeRequest { Code = "WELD", Name = "Сварка", OperationGroupId = 999 },
                default));
    }
}
