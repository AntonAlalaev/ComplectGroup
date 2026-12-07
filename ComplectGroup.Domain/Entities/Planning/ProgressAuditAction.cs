namespace ComplectGroup.Domain.Entities.Planning;

/// <summary>
/// Действие, зафиксированное в журнале изменений выработки.
/// </summary>
public enum ProgressAuditAction
{
    Created = 0,
    Updated = 1,
    Deleted = 2
}
