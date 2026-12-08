using System.ComponentModel.DataAnnotations;

namespace ComplectGroup.Web.Models;

/// <summary>
/// Форма редактирования детали.
/// </summary>
public class PartFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Название детали обязательно")]
    [StringLength(200, ErrorMessage = "Название детали не должно превышать 200 символов")]
    public string Name { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Выберите раздел")]
    public int ChapterId { get; set; }

    /// <summary>
    /// Покупное изделие (ПКИ)
    /// </summary>
    [Display(Name = "Покупное изделие (ПКИ)")]
    public bool IsPurchased { get; set; }
}
