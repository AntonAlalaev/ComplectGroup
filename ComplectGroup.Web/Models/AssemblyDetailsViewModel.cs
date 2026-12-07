using ComplectGroup.Application.DTOs;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ComplectGroup.Web.Models;

/// <summary>
/// Модель страницы просмотра и редактирования состава сборки.
/// </summary>
public class AssemblyDetailsViewModel
{
    public AssemblyDetailDto Assembly { get; set; } = new();

    public List<SelectListItem> PartOptions { get; set; } = new();

    public List<SelectListItem> AssemblyOptions { get; set; } = new();
}
