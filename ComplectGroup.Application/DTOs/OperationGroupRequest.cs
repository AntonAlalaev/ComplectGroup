using System.ComponentModel.DataAnnotations;

namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Запрос на создание/обновление группы операций
/// </summary>
public class OperationGroupRequest
{
    [Required(ErrorMessage = "Название группы операций обязательно")]
    [StringLength(200, ErrorMessage = "Название группы операций не должно превышать 200 символов")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Описание группы операций не должно превышать 1000 символов")]
    public string? Description { get; set; }

    /// <summary>
    /// Номер группы (передела) для сортировки в балансировке. Необязательно.
    /// </summary>
    [Range(0, 9999, ErrorMessage = "Номер группы должен быть от 0 до 9999")]
    public int? SortOrder { get; set; }
}
