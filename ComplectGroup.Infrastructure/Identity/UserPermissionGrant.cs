using System.ComponentModel.DataAnnotations;

namespace ComplectGroup.Infrastructure.Identity;

/// <summary>
/// Грант права (permission) пользователю.
/// Право без бригады (BrigadeId = null) — обычное «плоское» право.
/// Для прав с бригадной привязкой (например, «фиксация сдачи»):
/// BrigadeId = null — все бригады, конкретная бригада — только она.
/// </summary>
public class UserPermissionGrant
{
    /// <summary>Идентификатор гранта</summary>
    public int Id { get; set; }

    /// <summary>Пользователь</summary>
    public Guid UserId { get; set; }

    /// <summary>Код права (например, CanManagePlans)</summary>
    [Required]
    [MaxLength(100)]
    public string Permission { get; set; } = string.Empty;

    /// <summary>
    /// Бригада, к которой относится право. null — право без привязки
    /// (для бригадных прав — все бригады).
    /// </summary>
    public int? BrigadeId { get; set; }
}
