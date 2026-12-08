using System.ComponentModel.DataAnnotations;

namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Запрос на создание/обновление бригады
/// </summary>
public class BrigadeRequest
{
    [Required(ErrorMessage = "Название бригады обязательно")]
    [StringLength(200, ErrorMessage = "Название бригады не должно превышать 200 символов")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Описание бригады не должно превышать 1000 символов")]
    public string? Description { get; set; }

    /// <summary>
    /// Номер бригады для сортировки в формах и балансировке. Необязательно.
    /// </summary>
    [Range(0, 9999, ErrorMessage = "Номер бригады должен быть от 0 до 9999")]
    public int? SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    [Range(1, 1000, ErrorMessage = "Численность бригады должна быть от 1 до 1000 человек")]
    public int Headcount { get; set; } = 1;

    [Range(60, 1440, ErrorMessage = "Продолжительность смены должна быть от 60 до 1440 минут")]
    public int ShiftMinutes { get; set; } = 480;

    [Range(1, 3, ErrorMessage = "Количество смен должно быть от 1 до 3")]
    public int ShiftsPerDay { get; set; } = 1;

    [Range(1, 7, ErrorMessage = "Количество рабочих дней в неделю должно быть от 1 до 7")]
    public int WorkingDaysPerWeek { get; set; } = 5;

    /// <summary>
    /// Основной передел (группа операций)
    /// </summary>
    public int? OperationGroupId { get; set; }
}
