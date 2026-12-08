using System.ComponentModel.DataAnnotations;

namespace ComplectGroup.Web.Models;

/// <summary>
/// Модель формы создания/редактирования сборки.
/// </summary>
public class AssemblyFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Название сборки обязательно")]
    [StringLength(255, ErrorMessage = "Название сборки не должно превышать 255 символов")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Описание сборки не должно превышать 1000 символов")]
    public string? Description { get; set; }

    /// <summary>
    /// Покупное изделие (ПКИ): сборка покупается целиком, не производится
    /// </summary>
    [Display(Name = "Покупное изделие (ПКИ)")]
    public bool IsPurchased { get; set; }

    /// <summary>
    /// Шифр чертежа
    /// </summary>
    [StringLength(100, ErrorMessage = "Шифр чертежа не должен превышать 100 символов")]
    [Display(Name = "Шифр чертежа")]
    public string? DrawingCode { get; set; }
}
