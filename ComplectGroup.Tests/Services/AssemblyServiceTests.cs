using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Services;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Infrastructure.Data;
using ComplectGroup.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ComplectGroup.Tests.Services;

/// <summary>
/// Тесты сервиса сборок: состав, количество, вложенность и защита от циклов.
/// Используется SQLite in-memory.
/// </summary>
public class AssemblyServiceTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private AssemblyService _assemblyService = null!;
    private PartRepository _partRepository = null!;
    private ChapterRepository _chapterRepository = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        await _context.Database.EnsureCreatedAsync();

        _partRepository = new PartRepository(_context);
        _chapterRepository = new ChapterRepository(_context);
        _assemblyService = new AssemblyService(
            new AssemblyRepository(_context),
            _partRepository,
            NullLogger<AssemblyService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task CreateAssembly_And_RejectDuplicateName()
    {
        var assembly = await _assemblyService.CreateAsync(
            new AssemblyRequest { Name = "Корпус в сборе", Description = "Основная сборка" },
            default);

        Assert.Equal("Корпус в сборе", assembly.Name);
        Assert.Equal("Основная сборка", assembly.Description);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _assemblyService.CreateAsync(new AssemblyRequest { Name = "  корпус В СБОРЕ  " }, default));
    }

    [Fact]
    public async Task AddPartComponent_UpdateQuantity_And_Remove()
    {
        var assembly = await CreateAssemblyAsync("Корпус");
        var part = await CreatePartAsync("Панель");

        await _assemblyService.AddComponentAsync(new AssemblyComponentRequest
        {
            AssemblyId = assembly.Id,
            PartId = part.Id,
            Quantity = 3
        }, default);

        var details = await _assemblyService.GetByIdAsync(assembly.Id, default);
        var component = Assert.Single(details.Components);
        Assert.True(component.IsPart);
        Assert.Equal(part.Id, component.PartId);
        Assert.Equal("Панель", component.PartName);
        Assert.Equal(3, component.Quantity);

        await _assemblyService.UpdateComponentQuantityAsync(component.Id, 7, default);
        details = await _assemblyService.GetByIdAsync(assembly.Id, default);
        Assert.Equal(7, Assert.Single(details.Components).Quantity);

        await _assemblyService.RemoveComponentAsync(component.Id, default);
        details = await _assemblyService.GetByIdAsync(assembly.Id, default);
        Assert.Empty(details.Components);
    }

    [Fact]
    public async Task AddSubAssembly_And_ShowUsageInParent()
    {
        var parent = await CreateAssemblyAsync("Изделие");
        var child = await CreateAssemblyAsync("Узел");
        var part = await CreatePartAsync("Втулка");

        await _assemblyService.AddComponentAsync(new AssemblyComponentRequest
        {
            AssemblyId = child.Id,
            PartId = part.Id,
            Quantity = 2
        }, default);

        await _assemblyService.AddComponentAsync(new AssemblyComponentRequest
        {
            AssemblyId = parent.Id,
            ComponentAssemblyId = child.Id,
            Quantity = 4
        }, default);

        var parentDetails = await _assemblyService.GetByIdAsync(parent.Id, default);
        var childLink = Assert.Single(parentDetails.Components);
        Assert.False(childLink.IsPart);
        Assert.Equal(child.Id, childLink.ComponentAssemblyId);
        Assert.Equal("Узел", childLink.ComponentAssemblyName);
        Assert.Equal(4, childLink.Quantity);

        var childDetails = await _assemblyService.GetByIdAsync(child.Id, default);
        var usage = Assert.Single(childDetails.UsedIn);
        Assert.Equal(parent.Id, usage.AssemblyId);
        Assert.Equal("Изделие", usage.AssemblyName);
        Assert.Equal(4, usage.Quantity);
    }

    [Fact]
    public async Task RejectSelfInclusion_And_CyclicDependency()
    {
        var first = await CreateAssemblyAsync("Сборка А");
        var second = await CreateAssemblyAsync("Сборка Б");

        await _assemblyService.AddComponentAsync(new AssemblyComponentRequest
        {
            AssemblyId = first.Id,
            ComponentAssemblyId = second.Id,
            Quantity = 1
        }, default);

        var selfException = await Assert.ThrowsAsync<ArgumentException>(() =>
            _assemblyService.AddComponentAsync(new AssemblyComponentRequest
            {
                AssemblyId = first.Id,
                ComponentAssemblyId = first.Id,
                Quantity = 1
            }, default));
        Assert.Contains("сама в себя", selfException.Message);

        var cycleException = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _assemblyService.AddComponentAsync(new AssemblyComponentRequest
            {
                AssemblyId = second.Id,
                ComponentAssemblyId = first.Id,
                Quantity = 1
            }, default));
        Assert.Contains("циклическую", cycleException.Message);
    }

    [Fact]
    public async Task RejectDuplicateAndInvalidComponents()
    {
        var assembly = await CreateAssemblyAsync("Корпус");
        var part = await CreatePartAsync("Крышка");

        await _assemblyService.AddComponentAsync(new AssemblyComponentRequest
        {
            AssemblyId = assembly.Id,
            PartId = part.Id,
            Quantity = 1
        }, default);

        var duplicateException = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _assemblyService.AddComponentAsync(new AssemblyComponentRequest
            {
                AssemblyId = assembly.Id,
                PartId = part.Id,
                Quantity = 2
            }, default));
        Assert.Contains("уже входит", duplicateException.Message);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _assemblyService.AddComponentAsync(new AssemblyComponentRequest
            {
                AssemblyId = assembly.Id,
                PartId = part.Id,
                ComponentAssemblyId = assembly.Id,
                Quantity = 1
            }, default));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _assemblyService.AddComponentAsync(new AssemblyComponentRequest
            {
                AssemblyId = assembly.Id,
                PartId = part.Id,
                Quantity = 0
            }, default));
    }

    [Fact]
    public async Task DeleteAssembly_RemovesItFromParentComposition()
    {
        var parent = await CreateAssemblyAsync("Изделие");
        var child = await CreateAssemblyAsync("Узел");

        await _assemblyService.AddComponentAsync(new AssemblyComponentRequest
        {
            AssemblyId = parent.Id,
            ComponentAssemblyId = child.Id,
            Quantity = 1
        }, default);

        await _assemblyService.DeleteAsync(child.Id, default);

        var parentDetails = await _assemblyService.GetByIdAsync(parent.Id, default);
        Assert.Empty(parentDetails.Components);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _assemblyService.GetByIdAsync(child.Id, default));
    }

    private async Task<AssemblyDto> CreateAssemblyAsync(string name)
    {
        return await _assemblyService.CreateAsync(new AssemblyRequest { Name = name }, default);
    }

    private async Task<Part> CreatePartAsync(string name)
    {
        var chapter = new Chapter { Name = $"Раздел для {name}" };
        await _chapterRepository.AddAsync(chapter, default);

        var part = new Part { Name = name, Chapter = chapter };
        await _partRepository.AddAsync(part, default);
        return part;
    }
}
