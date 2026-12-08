using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ComplectGroup.Tests.Integration;

/// <summary>
/// Интеграционные тесты страницы балансировки и расчётного эндпоинта.
/// </summary>
public class BalancingFormTests : IAsyncLifetime
{
    private readonly string _dbPath;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public BalancingFormTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"complectgroup_balancing_ui_{Guid.NewGuid()}.db");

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
    public async Task BalancingPage_RequiresLogin_AndRendersForm()
    {
        var anonymous = await _client.GetAsync("/Balancing");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);

        await LoginAsAdminAsync();

        // По умолчанию — режим «по переделам» (колонки = бригады).
        var page = await _client.GetAsync("/Balancing");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("Балансировка по переделам", html);
        Assert.Contains("Только дефицитные позиции", html);
        Assert.Contains("Создать план", html);

        // Режим «по операциям» доступен по явному параметру.
        var operationsPage = await _client.GetAsync("/Balancing?mode=operations");
        Assert.Equal(HttpStatusCode.OK, operationsPage.StatusCode);

        var operationsHtml = await operationsPage.Content.ReadAsStringAsync();
        Assert.Contains("Балансировка по операциям", operationsHtml);
        Assert.Contains("Создать план", operationsHtml);
    }

    [Fact]
    public async Task BalancingData_ReturnsRowsWithDeficitAndNorms()
    {
        await LoginAsAdminAsync();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var chapter = new Chapter { Name = "Тестовый раздел" };
            var part = new Part { Name = "Тестовая деталь", Chapter = chapter };
            db.Chapters.Add(chapter);
            db.Parts.Add(part);
            await db.SaveChangesAsync();

            db.Complectations.Add(new Complectation
            {
                Number = "BAL-001",
                Customer = "Тестовый заказчик",
                ShippingDate = new DateOnly(2026, 12, 10),
                Status = ComplectationStatus.Draft,
                Positions = new List<Position>
                {
                    new() { PartId = part.Id, Quantity = 5 }
                }
            });
            await db.SaveChangesAsync();
        }

        var response = await _client.PostAsJsonAsync("/Balancing/Data", new
        {
            planPeriodStart = "2026-12-07",
            planPeriodEnd = "2026-12-13",
            shippingFrom = (string?)null,
            shippingTo = (string?)null,
            complectationIds = Array.Empty<int>(),
            chapterIds = Array.Empty<int>(),
            operationGroupIds = Array.Empty<int>(),
            onlyDeficit = false
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var rows = json.RootElement.GetProperty("rows");
        Assert.True(rows.GetArrayLength() >= 1);

        var row = rows.EnumerateArray()
            .First(r => r.GetProperty("complectationNumber").GetString() == "BAL-001");

        Assert.Equal(5, row.GetProperty("remainingQuantity").GetInt32());
        Assert.Equal(5, row.GetProperty("rowDeficit").GetInt32());
        Assert.Equal("Тестовая деталь", row.GetProperty("partName").GetString());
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
