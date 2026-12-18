namespace DishFinder.ViewModels
{
    public class MenuItemIndexViewModel
    {
        public string? SearchQuery { get; set; }
        public string SortBy { get; set; } = "relevance";
        public bool AvailableOnly { get; set; }
        public string? SelectedLocation { get; set; }
        public List<int> SelectedCuisines { get; set; } = new();
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }

        public IReadOnlyList<string> AvailableLocations { get; set; } = Array.Empty<string>();
        public List<CuisineOptionViewModel> AvailableCuisines { get; set; } = new();
        public List<MenuItemListItemViewModel> Items { get; set; } = new();

        // Counts only controls inside the Filters panel (searchQuery is tracked separately)
        public int ActiveFilterCount =>
            (!string.Equals(SortBy, "relevance", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            + (AvailableOnly ? 1 : 0)
            + (!string.IsNullOrWhiteSpace(SelectedLocation) ? 1 : 0)
            + (SelectedCuisines.Count > 0 ? 1 : 0)
            + (MinPrice.HasValue || MaxPrice.HasValue ? 1 : 0);

        public bool HasActiveFilters => ActiveFilterCount > 0;
    }

    public class MenuItemListItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Price { get; set; }
        public string? Description { get; set; }
        public bool IsAvailable { get; set; }
        public string? ImageUrl { get; set; }
        public int? StallId { get; set; }
        public string? StallName { get; set; }
        public string? StallNumber { get; set; }
        public string? StallOwnerId { get; set; }
        public string? StallLocation { get; set; }
        public string? CuisineName { get; set; }
    }
}
