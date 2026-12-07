namespace ComplectGroup.Application.DTOs;

/// <summary>
/// Модель типа производственной операции для передачи данных
/// </summary>
public class OperationTypeDto
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Идентификатор группы операций (если тип не входит в группу — null)
    /// </summary>
    public int? OperationGroupId { get; set; }

    /// <summary>
    /// Название группы операций
    /// </summary>
    public string? OperationGroupName { get; set; }

    /// <summary>
    /// Количество операций данного типа
    /// </summary>
    public int OperationsCount { get; set; }

    /// <summary>
    /// Суммарная плановая трудоёмкость операций данного типа
    /// </summary>
    public decimal TotalPlannedHours { get; set; }
}
