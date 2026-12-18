namespace DishFinder.ViewModels
{
    public class StallIndexViewModel
    {
        public string SortBy { get; set; } = "relevance";
        public string? StallNumber { get; set; }
        public string? SelectedLocation { get; set; }
        public List<int> SelectedCuisines { get; set; } = new();
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }

        public IReadOnlyList<string> AvailableLocations { get; set; } = Array.Empty<string>();
        public List<CuisineOptionViewModel> AvailableCuisines { get; set; } = new();
        public List<StallListItemViewModel> Stalls { get; set; } = new();

        public bool HasActiveFilters =>
            !string.Equals(SortBy, "relevance", StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrWhiteSpace(StallNumber)
            || !string.IsNullOrWhiteSpace(SelectedLocation)
            || SelectedCuisines.Count > 0
            || MinPrice.HasValue
            || MaxPrice.HasValue;
    }

    public class CuisineOptionViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class StallListItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string? StallNumber { get; set; }
        public string? Location { get; set; }
        public string? CuisineName { get; set; }
        public string? OwnerId { get; set; }
        public double? AverageRating { get; set; }
        public int ReviewCount { get; set; }
    }
}
