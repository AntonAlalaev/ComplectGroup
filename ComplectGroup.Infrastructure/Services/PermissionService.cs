using ComplectGroup.Infrastructure.Data;
using ComplectGroup.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ComplectGroup.Infrastructure.Services;

/// <summary>
/// Сервис для работы с правами (permissions).
/// Права хранятся грантами в таблице UserPermissionGrants;
/// legacy Permission-claims тоже учитываются (совместимость).
/// Роль Administrator подразумевает все права и все бригады.
/// </summary>
public class PermissionService : IPermissionService
{
    /// <summary>Право с бригадной привязкой: фиксация выработки/сдачи.</summary>
    public const string CanReportProgressPermission = "CanReportProgress";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    // Описание всех прав
    private static readonly List<PermissionInfo> AllPermissions = new()
    {
        // Базовые права
        new PermissionInfo
        {
            Name = "CanView",
            DisplayName = "Просмотр данных",
            Description = "Доступ к просмотру всех данных системы",
            Category = "Базовые права"
        },
        new PermissionInfo
        {
            Name = "CanIgnoreComplectations",
            DisplayName = "Игнорирование комплектаций",
            Description = "Возможность помечать комплектации как игнорируемые",
            Category = "Базовые права"
        },

        // Складские операции
        new PermissionInfo
        {
            Name = "CanReceive",
            DisplayName = "Приходование на склад",
            Description = "Возможность оформлять приход товаров на склад",
            Category = "Склад"
        },
        new PermissionInfo
        {
            Name = "CanShip",
            DisplayName = "Отгрузка со склада",
            Description = "Возможность оформлять отгрузку товаров со склада",
            Category = "Склад"
        },
        new PermissionInfo
        {
            Name = "CanCorrect",
            DisplayName = "Корректировка пересортицы",
            Description = "Возможность оформлять корректировки пересортицы",
            Category = "Склад"
        },

        // Управление комплектациями
        new PermissionInfo
        {
            Name = "CanImportComplectations",
            DisplayName = "Загрузка из Excel",
            Description = "Возможность загружать комплектации из Excel файлов",
            Category = "Комплектации"
        },
        new PermissionInfo
        {
            Name = "CanEditComplectations",
            DisplayName = "Редактирование комплектаций",
            Description = "Возможность создавать и редактировать комплектации",
            Category = "Комплектации"
        },
        new PermissionInfo
        {
            Name = "CanDeleteComplectations",
            DisplayName = "Удаление комплектаций",
            Description = "Возможность удалять комплектации",
            Category = "Комплектации"
        },

        // Планирование производства
        new PermissionInfo
        {
            Name = "CanManagePlans",
            DisplayName = "Создание и редактирование планов",
            Description = "Создание, изменение, утверждение и закрытие планов производства",
            Category = "Планирование"
        },

        // Нормирование
        new PermissionInfo
        {
            Name = "CanManageNorms",
            DisplayName = "Нормы и маршруты деталей",
            Description = "Ввод и редактирование норм (операций маршрута) деталей",
            Category = "Нормирование"
        },

        // Справочники
        new PermissionInfo
        {
            Name = "CanManageParts",
            DisplayName = "Управление деталями",
            Description = "Возможность создавать, редактировать и удалять детали и сборки",
            Category = "Справочники"
        },
        new PermissionInfo
        {
            Name = "CanManageChapters",
            DisplayName = "Управление разделами",
            Description = "Возможность создавать, редактировать и удалять разделы",
            Category = "Справочники"
        },
        new PermissionInfo
        {
            Name = "CanManageBrigades",
            DisplayName = "Управление бригадами",
            Description = "Возможность создавать, редактировать и удалять бригады",
            Category = "Справочники"
        },
        new PermissionInfo
        {
            Name = "CanManageOperationGroups",
            DisplayName = "Управление операциями",
            Description = "Возможность управлять типами и группами операций (переделами)",
            Category = "Справочники"
        },

        // Производственный учёт
        new PermissionInfo
        {
            Name = CanReportProgressPermission,
            DisplayName = "Фиксация сдачи (выработки)",
            Description = "Ввод выработки и сдача на склад по бригадам",
            Category = "Производственный учёт",
            IsBrigadeScoped = true
        }
    };

    // Права по умолчанию для ролей (используются при seed и создании пользователя)
    private static readonly Dictionary<string, List<string>> RolePermissions = new()
    {
        ["Guest"] = new() { "CanView", "CanIgnoreComplectations" },
        ["Operator"] = new() { "CanView", "CanIgnoreComplectations" },
        ["SeniorOperator"] = new() { "CanView", "CanIgnoreComplectations", "CanReceive", "CanShip", "CanCorrect", CanReportProgressPermission },
        ["Manager"] = new() { "CanView", "CanIgnoreComplectations", "CanReceive", "CanShip", "CanCorrect", "CanImportComplectations", "CanEditComplectations", "CanDeleteComplectations", "CanManagePlans", "CanManageNorms", "CanManageBrigades", "CanManageOperationGroups", CanReportProgressPermission },
        ["Administrator"] = new() { "CanView", "CanIgnoreComplectations", "CanReceive", "CanShip", "CanCorrect", "CanImportComplectations", "CanEditComplectations", "CanDeleteComplectations", "CanManageParts", "CanManageChapters", "CanManagePlans", "CanManageNorms", "CanManageBrigades", "CanManageOperationGroups", CanReportProgressPermission }
    };

    public PermissionService(UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    public Task<List<PermissionInfo>> GetAllPermissionsAsync()
        => Task.FromResult(AllPermissions);

    public async Task<List<string>> GetUserPermissionsAsync(ApplicationUser user, CancellationToken ct = default)
    {
        var result = new HashSet<string>();

        // Legacy claims (совместимость с существующими пользователями)
        var claims = await _userManager.GetClaimsAsync(user);
        foreach (var claim in claims.Where(c => c.Type == "Permission"))
            result.Add(claim.Value);

        // Гранты из таблицы
        var grants = await _context.UserPermissionGrants
            .AsNoTracking()
            .Where(g => g.UserId == user.Id)
            .ToListAsync(ct);
        foreach (var grant in grants)
            result.Add(grant.Permission);

        // Администратору — все права
        if (await _userManager.IsInRoleAsync(user, "Administrator"))
        {
            foreach (var permission in AllPermissions)
                result.Add(permission.Name);
        }

        return result.ToList();
    }

    public async Task SetUserPermissionsAsync(ApplicationUser user, List<string> permissions, CancellationToken ct = default)
    {
        var wanted = permissions.Distinct().ToHashSet();

        // 1. Гранты: заменяем «плоские», бригадные (с конкретной бригадой) не трогаем.
        var existingGrants = await _context.UserPermissionGrants
            .Where(g => g.UserId == user.Id)
            .ToListAsync(ct);

        var flatGrants = existingGrants.Where(g => g.BrigadeId == null).ToList();
        var brigadeGrants = existingGrants.Where(g => g.BrigadeId != null).ToList();

        foreach (var grant in flatGrants.Where(g => !wanted.Contains(g.Permission)))
            _context.UserPermissionGrants.Remove(grant);

        foreach (var permission in wanted.Where(p => !flatGrants.Any(g => g.Permission == p)))
        {
            _context.UserPermissionGrants.Add(new UserPermissionGrant
            {
                UserId = user.Id,
                Permission = permission,
                BrigadeId = null
            });
        }

        await _context.SaveChangesAsync(ct);

        // 2. Бригадное право в списке = «все бригады»: грант без бригады уже добавлен выше.
        //    Если права нет в списке — конкретные бригады сохраняем (ими управляет страница прав).

        // 3. Claims: зеркалируем плоский список для совместимости политик RequireClaim.
        var currentClaims = await _userManager.GetClaimsAsync(user);
        var permissionClaims = currentClaims.Where(c => c.Type == "Permission").ToList();

        foreach (var claim in permissionClaims.Where(c => !wanted.Contains(c.Value)))
            await _userManager.RemoveClaimAsync(user, claim);

        foreach (var permission in wanted.Where(p => !permissionClaims.Any(c => c.Value == p)))
            await _userManager.AddClaimAsync(user, new Claim("Permission", permission));
    }

    public async Task<List<UserPermissionGrantInfo>> GetUserGrantsAsync(Guid userId, CancellationToken ct = default)
    {
        var grants = await _context.UserPermissionGrants
            .AsNoTracking()
            .Where(g => g.UserId == userId)
            .Select(g => new { g.Permission, g.BrigadeId })
            .ToListAsync(ct);

        return grants
            .Select(g => new UserPermissionGrantInfo { Permission = g.Permission, BrigadeId = g.BrigadeId })
            .ToList();
    }

    public async Task SetUserGrantsAsync(Guid userId, List<UserPermissionGrantInfo> grants, CancellationToken ct = default)
    {
        var old = await _context.UserPermissionGrants
            .Where(g => g.UserId == userId)
            .ToListAsync(ct);
        _context.UserPermissionGrants.RemoveRange(old);

        var seen = new HashSet<(string, int?)>();
        foreach (var grant in grants)
        {
            var key = (grant.Permission, grant.BrigadeId);
            if (!seen.Add(key))
                continue;

            _context.UserPermissionGrants.Add(new UserPermissionGrant
            {
                UserId = userId,
                Permission = grant.Permission,
                BrigadeId = grant.BrigadeId
            });
        }

        await _context.SaveChangesAsync(ct);

        // Зеркалим «плоские» права в claims для политик RequireClaim.
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user != null)
        {
            var flat = grants
                .Where(g => g.BrigadeId == null)
                .Select(g => g.Permission)
                .Distinct()
                .ToList();
            await SetUserPermissionsAsync(user, flat, ct);
        }
    }

    public async Task<bool> IsGrantedAsync(Guid userId, string permission, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
            return false;

        if (await _userManager.IsInRoleAsync(user, "Administrator"))
            return true;

        var hasGrant = await _context.UserPermissionGrants
            .AsNoTracking()
            .AnyAsync(g => g.UserId == userId && g.Permission == permission, ct);
        if (hasGrant)
            return true;

        // Legacy claims
        var claims = await _userManager.GetClaimsAsync(user);
        return claims.Any(c => c.Type == "Permission" && c.Value == permission);
    }

    public async Task<bool> CanAccessBrigadeAsync(Guid userId, string permission, int brigadeId, CancellationToken ct = default)
    {
        var accessible = await GetAccessibleBrigadeIdsAsync(userId, permission, ct);
        return accessible == null || accessible.Contains(brigadeId);
    }

    public async Task<List<int>?> GetAccessibleBrigadeIdsAsync(Guid userId, string permission, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
            return new List<int>();

        if (await _userManager.IsInRoleAsync(user, "Administrator"))
            return null; // все бригады

        var grants = await _context.UserPermissionGrants
            .AsNoTracking()
            .Where(g => g.UserId == userId && g.Permission == permission)
            .Select(g => g.BrigadeId)
            .ToListAsync(ct);

        if (grants.Contains(null))
            return null; // грант «все бригады»

        return grants.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
    }

    public async Task SyncClaimsToGrantsAsync(CancellationToken ct = default)
    {
        // Переносим Permission-claims в гранты (плоские), чтобы старые
        // пользователи продолжали работать и в новой модели.
        var users = await _userManager.Users.ToListAsync(ct);

        foreach (var user in users)
        {
            var claims = await _userManager.GetClaimsAsync(user);
            var permissionClaims = claims
                .Where(c => c.Type == "Permission")
                .Select(c => c.Value)
                .Distinct()
                .ToList();

            if (permissionClaims.Count == 0)
                continue;

            var existingGrants = await _context.UserPermissionGrants
                .Where(g => g.UserId == user.Id && g.BrigadeId == null)
                .Select(g => g.Permission)
                .ToListAsync(ct);

            foreach (var permission in permissionClaims.Where(p => !existingGrants.Contains(p)))
            {
                _context.UserPermissionGrants.Add(new UserPermissionGrant
                {
                    UserId = user.Id,
                    Permission = permission,
                    BrigadeId = null
                });
            }
        }

        await _context.SaveChangesAsync(ct);
    }

    public List<string> GetDefaultPermissionsForRole(string roleName)
        => RolePermissions.TryGetValue(roleName, out var perms) ? perms : new List<string>();

    public PermissionInfo? GetPermissionInfo(string permissionName)
        => AllPermissions.FirstOrDefault(p => p.Name == permissionName);
}
