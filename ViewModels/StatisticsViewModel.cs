using Microsoft.AspNetCore.Mvc.Rendering;

namespace DishFinder.ViewModels
{
    public class StatisticsViewModel
    {
        // Filters
        public string Period { get; set; } = "day";          // day | week | month
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int? MenuItemId { get; set; }
        public List<SelectListItem> FoodOptions { get; set; } = new();

        // Totals for the selected range
        public int TotalUnits { get; set; }
        public decimal TotalRevenue { get; set; }

        // Chart series (same length: one entry per day/week/month)
        public List<string> ChartLabels { get; set; } = new();
        public List<int> ChartUnits { get; set; } = new();
        public List<decimal> ChartRevenue { get; set; } = new();

        // Per-menu-item breakdown
        public List<FoodStatRow> Foods { get; set; } = new();
    }

    public class FoodStatRow
    {
        public int MenuItemId { get; set; }
        public string Name { get; set; } = "";
        public string StallName { get; set; } = "";
        public bool IsAvailable { get; set; }
        public int UnitsSold { get; set; }
        public decimal Revenue { get; set; }
        public int? Stock { get; set; }
    }
}
