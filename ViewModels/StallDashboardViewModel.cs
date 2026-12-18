using DishFinder.Models;

namespace DishFinder.ViewModels
{
    public class StallDashboardViewModel
    {
        public int StallId { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string? ImageUrl { get; set; }
        public string? StallNumber { get; set; }
        public string? Location { get; set; }
        public List<string> Tags { get; set; } = new();
        public decimal? StartingPrice { get; set; }
        public string? FormattedOpeningHours { get; set; }
        public double? AverageRating { get; set; }
        public int ReviewCount { get; set; }

        public string ActiveTab { get; set; } = "menu";
        public int MenuItemCount { get; set; }
        public int OrderCount { get; set; }

        public List<DashboardMenuItemViewModel> MenuItems { get; set; } = new();
        public List<Order> Orders { get; set; } = new();
        public StallFormViewModel? SettingsForm { get; set; }
    }

    public class DashboardMenuItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Price { get; set; }
        public string? Description { get; set; }
        public bool IsAvailable { get; set; }
        public string? ImageUrl { get; set; }
    }
}
