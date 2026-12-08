using ComplectGroup.Application.DTOs;

namespace ComplectGroup.Web.Models;

/// <summary>
/// Страница «Детали» с фильтрами: раздел, поиск, наличие маршрута и остатка.
/// </summary>
public class PartsIndexViewModel
{
    public List<Row> Items { get; set; } = new();

    public int TotalItems { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalItems / (double)PageSize) : 1;

    // Фильтры
    public int? ChapterId { get; set; }
    public string? Search { get; set; }
    public string RouteFilter { get; set; } = "all";   // all | with | without
    public string StockFilter { get; set; } = "all";   // all | with | without

    public List<ChapterDto> Chapters { get; set; } = new();

    public class Row
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int ChapterId { get; set; }
        public string ChapterName { get; set; } = string.Empty;
        public int OperationsCount { get; set; }
        public int AvailableQuantity { get; set; }

        /// <summary>
        /// Покупное изделие (ПКИ)
        /// </summary>
        public bool IsPurchased { get; set; }
    }
}
