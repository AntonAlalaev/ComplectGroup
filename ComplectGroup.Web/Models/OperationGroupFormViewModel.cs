using System.ComponentModel.DataAnnotations;

namespace ComplectGroup.Web.Models;

public class OperationGroupFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Название группы операций обязательно")]
    [StringLength(200, ErrorMessage = "Название группы операций не должно превышать 200 символов")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Описание группы операций не должно превышать 1000 символов")]
    public string? Description { get; set; }
}
