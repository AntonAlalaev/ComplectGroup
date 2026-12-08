using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ComplectGroup.Tests.Integration;

/// <summary>
/// Интеграционные тесты страницы «Нормирование на основе комплектаций».
/// </summary>
public class NormsByComplectationsTests : IAsyncLifetime
{
    private readonly string _dbPath;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public NormsByComplectationsTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"complectgroup_norms_ui_{Guid.NewGuid()}.db");

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((_, cfg) =>
                {
                    cfg.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}"
                    });
                });
            });

        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();

        try
        {
            if (File.Exists(_dbPath))
                File.Delete(_dbPath);
        }
        catch (IOException)
        {
            // Файл может быть ещё занят пулом соединений SQLite.
        }
    }

    [Fact]
    public async Task Page_RequiresLogin_AndRendersForm()
    {
        var anonymous = await _client.GetAsync("/Planning/NormsByComplectations");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);

        await LoginAsAdminAsync();

        var page = await _client.GetAsync("/Planning/NormsByComplectations");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("Нормирование на основе комплектаций", html);
        Assert.Contains("Только детали без норм", html);
    }

    [Fact]
    public async Task Data_ReturnsRows_WithNormsAndWithout()
    {
        await LoginAsAdminAsync();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var chapter = new Chapter { Name = "Раздел норм" };
            var partWithRoute = new Part { Name = "Деталь с нормой", Chapter = chapter };
            var partWithoutRoute = new Part { Name = "Деталь без нормы", Chapter = chapter };
            var brigade = new Brigade { Name = "Бригада норм" };
            var operationType = new OperationType { Code = "NRM", Name = "Нормируемая" };

            db.AddRange(chapter, partWithRoute, partWithoutRoute, brigade, operationType);
            await db.SaveChangesAsync();

            db.PartOperations.Add(new PartOperation
            {
                PartId = partWithRoute.Id,
                BrigadeId = brigade.Id,
                OperationTypeId = operationType.Id,
                SequenceNumber = 1,
                PlannedLaborHours = 0.75m,
                IsActive = true
            });
            await db.SaveChangesAsync();

            db.Complectations.Add(new Complectation
            {
                Number = "NORM-001",
                Customer = "Заказчик норм",
                ShippingDate = new DateOnly(2026, 12, 20),
                Status = ComplectationStatus.Draft,
                Positions = new List<Position>
                {
                    new() { PartId = partWithRoute.Id, Quantity = 8 },
                    new() { PartId = partWithoutRoute.Id, Quantity = 3 }
                }
            });
            await db.SaveChangesAsync();
        }

        var response = await _client.PostAsJsonAsync("/Planning/NormsByComplectationsData", new
        {
            planPeriodStart = "2026-12-07",
            planPeriodEnd = "2026-12-13",
            complectationIds = Array.Empty<int>(),
            chapterIds = Array.Empty<int>(),
            operationGroupIds = Array.Empty<int>(),
            byBrigade = false,
            onlyDeficit = false
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var rows = json.RootElement.GetProperty("rows");
        Assert.Equal(2, rows.GetArrayLength());

        var withNorm = rows.EnumerateArray()
            .First(r => r.GetProperty("partName").GetString() == "Деталь с нормой");
        Assert.Equal(8, withNorm.GetProperty("remainingQuantity").GetInt32());
        Assert.Equal(0.75m, withNorm.GetProperty("totalNormHours").GetDecimal());
        Assert.True(withNorm.GetProperty("norms").GetArrayLength() > 0);

        var withoutNorm = rows.EnumerateArray()
            .First(r => r.GetProperty("partName").GetString() == "Деталь без нормы");
        Assert.Equal(3, withoutNorm.GetProperty("remainingQuantity").GetInt32());
        Assert.Equal(0m, withoutNorm.GetProperty("totalNormHours").GetDecimal());
        Assert.Empty(withoutNorm.GetProperty("norms").EnumerateArray());
    }

    [Fact]
    public async Task Data_HidesPurchasedParts_WhenFilterEnabled()
    {
        await LoginAsAdminAsync();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var chapter = new Chapter { Name = "Раздел ПКИ" };
            var usualPart = new Part { Name = "Обычная деталь", Chapter = chapter };
            var purchasedPart = new Part { Name = "ПКИ-деталь", Chapter = chapter, IsPurchased = true };
            var purchasedAssembly = new Assembly { Name = "ПКИ-сборка", IsPurchased = true };
            var partInPurchasedAssembly = new Part { Name = "Деталь внутри ПКИ-сборки", Chapter = chapter };

            db.AddRange(chapter, usualPart, purchasedPart, purchasedAssembly, partInPurchasedAssembly);
            await db.SaveChangesAsync();

            db.AssemblyComponents.Add(new AssemblyComponent
            {
                AssemblyId = purchasedAssembly.Id,
                PartId = partInPurchasedAssembly.Id,
                Quantity = 2
            });
            await db.SaveChangesAsync();

            db.Complectations.Add(new Complectation
            {
                Number = "PKI-001",
                Customer = "Заказчик ПКИ",
                ShippingDate = new DateOnly(2026, 12, 25),
                Status = ComplectationStatus.Draft,
                Positions = new List<Position>
                {
                    new() { PartId = usualPart.Id, Quantity = 5 },
                    new() { PartId = purchasedPart.Id, Quantity = 4 },
                    new() { PartId = partInPurchasedAssembly.Id, Quantity = 3 }
                }
            });
            await db.SaveChangesAsync();
        }

        async Task<List<string>> GetRowNamesAsync(bool hidePurchased)
        {
            var response = await _client.PostAsJsonAsync("/Planning/NormsByComplectationsData", new
            {
                planPeriodStart = "2026-12-22",
                planPeriodEnd = "2026-12-28",
                complectationIds = Array.Empty<int>(),
                chapterIds = Array.Empty<int>(),
                operationGroupIds = Array.Empty<int>(),
                byBrigade = false,
                onlyDeficit = false,
                hidePurchased
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("rows").EnumerateArray()
                .Select(r => r.GetProperty("partName").GetString()!)
                .ToList();
        }

        // Без фильтра — все три строки.
        var all = await GetRowNamesAsync(false);
        Assert.Equal(3, all.Count);

        // С фильтром — ПКИ-деталь и деталь внутри ПКИ-сборки скрыты.
        var filtered = await GetRowNamesAsync(true);
        var expected = Assert.Single(filtered);
        Assert.Equal("Обычная деталь", expected);
    }

    private async Task LoginAsAdminAsync()
    {
        var loginPage = await _client.GetAsync("/Account/Login");
        Assert.Equal(HttpStatusCode.OK, loginPage.StatusCode);
        var loginHtml = await loginPage.Content.ReadAsStringAsync();

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = ExtractAntiForgeryToken(loginHtml),
            ["Email"] = "admin@complectgroup.com",
            ["Password"] = "Admin123!"
        });

        var login = await _client.PostAsync("/Account/Login", form);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
    }

    private static string ExtractAntiForgeryToken(string html)
    {
        var match = Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase);

        Assert.True(match.Success, "Anti-forgery token not found in HTML");
        return match.Groups[1].Value;
    }
}
