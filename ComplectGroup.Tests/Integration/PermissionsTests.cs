using System.Net;
using System.Text.RegularExpressions;
using ComplectGroup.Infrastructure.Identity;
using ComplectGroup.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ComplectGroup.Tests.Integration;

/// <summary>
/// Интеграционные тесты модуля прав доступа: гранты, бригадные права,
/// страница «Права доступа пользователя».
/// </summary>
public class PermissionsTests : IAsyncLifetime
{
    private readonly string _dbPath;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public PermissionsTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"complectgroup_permissions_{Guid.NewGuid()}.db");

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
    public async Task CanAccessBrigade_FollowsGrants()
    {
        var (brigadierId, masterId, adminId) = await SetupUsersAsync();

        // Бригадир: право только на бригаду 1.
        var brigadierAccessible = await GetAccessibleBrigadesAsync(brigadierId);
        Assert.NotNull(brigadierAccessible);
        Assert.Single(brigadierAccessible, 1);
        Assert.True(await IsBrigadeAccessibleAsync(brigadierId, 1));
        Assert.False(await IsBrigadeAccessibleAsync(brigadierId, 2));

        // Мастер: право на все бригады (грант без бригады).
        var masterAccessible = await GetAccessibleBrigadesAsync(masterId);
        Assert.Null(masterAccessible);
        Assert.True(await IsBrigadeAccessibleAsync(masterId, 2));

        // Без права — ни одной бригады и нет прав на планы.
        var plainUserId = await CreateUserAsync("plain@permissions.test", "Plain123!");
        var plainAccessible = await GetAccessibleBrigadesAsync(plainUserId);
        Assert.NotNull(plainAccessible);
        Assert.Empty(plainAccessible);
        Assert.False(await IsGrantedAsync(plainUserId, "CanManagePlans"));

        // Administrator — все бригады и все права.
        Assert.NotNull(adminId);
        Assert.Null(await GetAccessibleBrigadesAsync(adminId!.Value));
        Assert.True(await IsGrantedAsync(adminId.Value, "CanManagePlans"));
    }

    [Fact]
    public async Task EditPermissionsPage_RequiresLogin()
    {
        var anonymous = await _client.GetAsync("/Account/EditPermissions/00000000-0000-0000-0000-000000000001");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
    }

    [Fact]
    public async Task EditPermissionsPage_SavesBrigadeGrants()
    {
        await LoginAsAdminAsync();

        // Бригады в свежей БД
        Guid userId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ComplectGroup.Infrastructure.Data.AppDbContext>();
            db.Brigades.Add(new ComplectGroup.Domain.Entities.Planning.Brigade { Name = "Бригада прав 1", IsActive = true });
            db.Brigades.Add(new ComplectGroup.Domain.Entities.Planning.Brigade { Name = "Бригада прав 2", IsActive = true });
            await db.SaveChangesAsync();

            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser
            {
                UserName = "testbrig@permissions.test",
                Email = "testbrig@permissions.test",
                FullName = "Тестовый бригадир"
            };
            var result = await userManager.CreateAsync(user, "TestBrig123!");
            Assert.True(result.Succeeded, string.Join(";", result.Errors.Select(e => e.Description)));
            userId = user.Id;
        }

        // Страница прав: есть чекбоксы и бригады
        var page = await _client.GetAsync($"/Account/EditPermissions/{userId}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();

        // Razor кодирует кириллицу @-выражений в HTML-entities — декодируем для проверок.
        var decoded = System.Net.WebUtility.HtmlDecode(html);

        // Проверяем, что бригады вообще видны сервису (диагностика)
        using (var diag = _factory.Services.CreateScope())
        {
            var brigadeService = diag.ServiceProvider.GetRequiredService<ComplectGroup.Application.Interfaces.IBrigadeService>();
            var all = await brigadeService.GetAllAsync(default);
            Assert.Equal(2, all.Count);
        }

        Assert.Contains("Все бригады", html);
        Assert.Contains("Бригада прав 1", decoded);
        Assert.Contains("Фиксация сдачи", decoded);

        // Сохраняем: CanView + сдача по бригаде 1 (не все бригады)
        var token = ExtractAntiForgeryToken(html);
        var form = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("__RequestVerificationToken", token),
            new KeyValuePair<string, string>("id", userId.ToString()),
            new KeyValuePair<string, string>("selectedPermissions", "CanView"),
            new KeyValuePair<string, string>("selectedPermissions", "CanReportProgress"),
            new KeyValuePair<string, string>("allBrigades", "false"),
            new KeyValuePair<string, string>("selectedBrigades", "1")
        });
        var save = await _client.PostAsync("/Account/EditPermissions", form);
        Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);

        // Проверяем гранты: бригада 1 доступна, бригада 2 — нет
        using (var scope = _factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
            Assert.True(await service.CanAccessBrigadeAsync(
                userId, PermissionService.CanReportProgressPermission, 1));
            Assert.False(await service.CanAccessBrigadeAsync(
                userId, PermissionService.CanReportProgressPermission, 2));
            Assert.True(await service.IsGrantedAsync(userId, "CanView"));
        }
    }

    private async Task<(Guid Brigadier, Guid Master, Guid? Admin)> SetupUsersAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var brigadier = await CreateUserAsync("brigadier1@permissions.test", "Brig12345!");
        var master = await CreateUserAsync("master@permissions.test", "Master12345!");

        await service.SetUserGrantsAsync(brigadier, new List<UserPermissionGrantInfo>
        {
            new() { Permission = PermissionService.CanReportProgressPermission, BrigadeId = 1 }
        });
        await service.SetUserGrantsAsync(master, new List<UserPermissionGrantInfo>
        {
            new() { Permission = PermissionService.CanReportProgressPermission, BrigadeId = null }
        });

        var admin = await userManager.FindByNameAsync("admin@complectgroup.com");

        return (brigadier, master, admin?.Id);
    }

    /// <summary>Выполнить действие над сервисом прав в свежем scope.</summary>
    private async Task<T> WithPermissionServiceAsync<T>(Func<IPermissionService, Task<T>> action)
    {
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        return await action(service);
    }

    private Task<bool> IsBrigadeAccessibleAsync(Guid userId, int brigadeId)
        => WithPermissionServiceAsync(s =>
            s.CanAccessBrigadeAsync(userId, PermissionService.CanReportProgressPermission, brigadeId));

    private Task<List<int>?> GetAccessibleBrigadesAsync(Guid userId)
        => WithPermissionServiceAsync(s =>
            s.GetAccessibleBrigadeIdsAsync(userId, PermissionService.CanReportProgressPermission));

    private Task<bool> IsGrantedAsync(Guid userId, string permission)
        => WithPermissionServiceAsync(s => s.IsGrantedAsync(userId, permission));

    private async Task<Guid> CreateUserAsync(string email, string password)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByNameAsync(email);
        if (user != null)
            return user.Id;

        var created = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = email.Split('@')[0]
        };
        var result = await userManager.CreateAsync(created, password);
        Assert.True(result.Succeeded, string.Join(";", result.Errors.Select(e => e.Description)));
        return created.Id;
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
