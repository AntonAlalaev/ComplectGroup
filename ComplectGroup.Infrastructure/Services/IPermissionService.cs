using ComplectGroup.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

namespace ComplectGroup.Infrastructure.Services;

/// <summary>
/// Сервис для работы с правами (permissions)
/// </summary>
public interface IPermissionService
{
    /// <summary>
    /// Получить все доступные права с описанием
    /// </summary>
    Task<List<PermissionInfo>> GetAllPermissionsAsync();

    /// <summary>
    /// Получить права пользователя (плоские коды: гранты + legacy claims)
    /// </summary>
    Task<List<string>> GetUserPermissionsAsync(ApplicationUser user, CancellationToken ct = default);

    /// <summary>
    /// Назначить права пользователю (плоский набор; бригадные гранты с конкретными
    /// бригадами сохраняются). Право CanReportProgress в списке означает «все бригады».
    /// </summary>
    Task SetUserPermissionsAsync(ApplicationUser user, List<string> permissions, CancellationToken ct = default);

    /// <summary>
    /// Получить все гранты пользователя (в т.ч. бригадные)
    /// </summary>
    Task<List<UserPermissionGrantInfo>> GetUserGrantsAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Сохранить гранты пользователя: старые заменяются полностью
    /// (права без бригады + бригадные).
    /// </summary>
    Task SetUserGrantsAsync(Guid userId, List<UserPermissionGrantInfo> grants, CancellationToken ct = default);

    /// <summary>
    /// Есть ли у пользователя право (грант, legacy claim или роль Administrator).
    /// </summary>
    Task<bool> IsGrantedAsync(Guid userId, string permission, CancellationToken ct = default);

    /// <summary>
    /// Может ли пользователь выполнять бригадное право (например, фиксировать сдачу)
    /// для конкретной бригады: роль Administrator, грант «все бригады»
    /// или грант на эту бригаду.
    /// </summary>
    Task<bool> CanAccessBrigadeAsync(Guid userId, string permission, int brigadeId, CancellationToken ct = default);

    /// <summary>
    /// Список бригад, доступных пользователю по бригадному праву.
    /// null — все бригады (грант без бригады или роль Administrator),
    /// пустой список — ни одной.
    /// </summary>
    Task<List<int>?> GetAccessibleBrigadeIdsAsync(Guid userId, string permission, CancellationToken ct = default);

    /// <summary>
    /// Разовый перенос legacy Permission-claims в гранты (идемпотентно).
    /// </summary>
    Task SyncClaimsToGrantsAsync(CancellationToken ct = default);

    /// <summary>
    /// Получить права по умолчанию для роли
    /// </summary>
    List<string> GetDefaultPermissionsForRole(string roleName);

    /// <summary>
    /// Получить описание права
    /// </summary>
    PermissionInfo? GetPermissionInfo(string permissionName);
}

/// <summary>
/// Информация о праве (permission)
/// </summary>
public class PermissionInfo
{
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;

    /// <summary>
    /// Право с бригадной привязкой: выдаётся на все бригады или на конкретные.
    /// </summary>
    public bool IsBrigadeScoped { get; set; }
}

/// <summary>
/// Грант права: код права + опциональная бригада.
/// </summary>
public class UserPermissionGrantInfo
{
    public string Permission { get; set; } = string.Empty;
    public int? BrigadeId { get; set; }
}
