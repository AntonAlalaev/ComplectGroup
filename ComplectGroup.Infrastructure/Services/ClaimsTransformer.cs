using ComplectGroup.Infrastructure.Data;
using ComplectGroup.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace ComplectGroup.Infrastructure.Services;

/// <summary>
/// Преобразователь claims - добавляет права пользователя при каждой аутентификации:
/// legacy Permission-claims, «плоские» гранты из UserPermissionGrants
/// и (для роли Administrator) все права каталога.
/// </summary>
public class ClaimsTransformer : IClaimsTransformation
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;
    private readonly PermissionService _permissionService;

    public ClaimsTransformer(
        UserManager<ApplicationUser> userManager,
        AppDbContext context,
        PermissionService permissionService)
    {
        _userManager = userManager;
        _context = context;
        _permissionService = permissionService;
    }

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity || !principal.Identity.IsAuthenticated)
        {
            return principal;
        }

        var userId = _userManager.GetUserId(principal);
        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userIdGuid))
        {
            return principal;
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return principal;
        }

        // Получаем claims пользователя из базы
        var userClaims = await _userManager.GetClaimsAsync(user);

        // Добавляем claims из базы в текущий principal
        foreach (var claim in userClaims.Where(c => !identity.HasClaim(c.Type, c.Value)))
        {
            identity.AddClaim(claim);
        }

        // «Плоские» гранты прав из таблицы — как Permission claims
        // (для политик RequireClaim("Permission", ...)).
        var flatGrants = await _context.UserPermissionGrants
            .AsNoTracking()
            .Where(g => g.UserId == userIdGuid && g.BrigadeId == null)
            .Select(g => g.Permission)
            .ToListAsync();

        foreach (var permission in flatGrants)
        {
            var claim = new Claim("Permission", permission);
            if (!identity.HasClaim(claim.Type, claim.Value))
            {
                identity.AddClaim(claim);
            }
        }

        // Добавляем роли как claims; Administrator получает все права каталога.
        var roles = await _userManager.GetRolesAsync(user);
        foreach (var role in roles)
        {
            var roleClaim = new Claim(ClaimTypes.Role, role);
            if (!identity.HasClaim(roleClaim.Type, roleClaim.Value))
            {
                identity.AddClaim(roleClaim);
            }
        }

        if (roles.Contains("Administrator"))
        {
            foreach (var permission in await _permissionService.GetAllPermissionsAsync())
            {
                var claim = new Claim("Permission", permission.Name);
                if (!identity.HasClaim(claim.Type, claim.Value))
                {
                    identity.AddClaim(claim);
                }
            }
        }

        return principal;
    }
}
