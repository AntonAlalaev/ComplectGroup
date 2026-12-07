using System.Net;
using System.Text.RegularExpressions;
using ComplectGroup.Application.DTOs;
using ComplectGroup.Application.Interfaces;
using ComplectGroup.Domain.Entities;
using ComplectGroup.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ComplectGroup.Tests.Integration;

/// <summary>
/// Регрессионный тест для формы добавления компонента в сборку.
/// Ранее поля формы назывались NewComponent.*, из-за чего AssemblyId не попадал
/// в модель и пользователь получал ошибку "Сборка с ID 0 не найдена".
/// </summary>
public class AssemblyDetailsFormTests : IAsyncLifetime
{
    private readonly string _dbPath;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public AssemblyDetailsFormTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"complectgroup_assembly_ui_{Guid.NewGuid()}.db");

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
            // Файл может быть ещё занят пулом соединений SQLite — не валим тест.
        }
    }

    [Fact]
    public async Task AddComponent_Form_BindsAssemblyId_AndAddsPart()
    {
        await LoginAsAdminAsync();

        int assemblyId;
        int partId;

        using (var scope = _factory.Services.CreateScope())
        {
            var assemblyService = scope.ServiceProvider.GetRequiredService<IAssemblyService>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var assembly = await assemblyService.CreateAsync(
                new AssemblyRequest { Name = "UI Smoke Assembly" }, default);
            assemblyId = assembly.Id;

            var chapter = new Chapter { Name = "UI Smoke Chapter" };
            var part = new Part { Name = "UI Smoke Part", Chapter = chapter };
            db.Chapters.Add(chapter);
            db.Parts.Add(part);
            await db.SaveChangesAsync();
            partId = part.Id;
        }

        // 1. Страница сборки должна отдавать поле с именем AssemblyId,
        //    а не NewComponent.AssemblyId (иначе модель не свяжется).
        var detailsPage = await _client.GetAsync($"/Assemblies/Details/{assemblyId}");
        Assert.Equal(HttpStatusCode.OK, detailsPage.StatusCode);
        var detailsHtml = await detailsPage.Content.ReadAsStringAsync();

        Assert.Contains($"name=\"AssemblyId\" value=\"{assemblyId}\"", detailsHtml);
        Assert.DoesNotContain("NewComponent.", detailsHtml);

        // 2. Отправляем форму так же, как её отправляет браузер.
        var token = ExtractAntiForgeryToken(detailsHtml);
        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["AssemblyId"] = assemblyId.ToString(),
            ["ComponentKind"] = "part",
            ["PartId"] = partId.ToString(),
            ["ComponentAssemblyId"] = string.Empty,
            ["Quantity"] = "2"
        });

        var post = await _client.PostAsync("/Assemblies/AddComponent", form);

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal($"/Assemblies/Details/{assemblyId}", post.Headers.Location?.OriginalString);

        // 3. Деталь действительно добавилась, ошибки про ID 0 нет.
        var afterPost = await _client.GetAsync($"/Assemblies/Details/{assemblyId}");
        Assert.Equal(HttpStatusCode.OK, afterPost.StatusCode);
        var afterHtml = await afterPost.Content.ReadAsStringAsync();

        Assert.Contains("UI Smoke Part", afterHtml);
        Assert.DoesNotContain("ID 0", afterHtml);
        Assert.DoesNotContain("Не удалось определить сборку", afterHtml);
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
