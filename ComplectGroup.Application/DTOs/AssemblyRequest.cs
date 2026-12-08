using System.ComponentModel.DataAnnotations;

namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Запрос на создание/редактирование сборки.
/// </summary>
public class AssemblyRequest
{
    [Required(ErrorMessage = "Название сборки обязательно")]
    [StringLength(255, ErrorMessage = "Название сборки не должно превышать 255 символов")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Описание сборки не должно превышать 1000 символов")]
    public string? Description { get; set; }

    /// <summary>
    /// Шифр чертежа сборки
    /// </summary>
    [StringLength(100, ErrorMessage = "Шифр чертежа не должен превышать 100 символов")]
    public string? DrawingCode { get; set; }

    /// <summary>
    /// Покупное изделие (ПКИ): сборка покупается целиком, не производится
    /// </summary>
    public bool IsPurchased { get; set; }
}
