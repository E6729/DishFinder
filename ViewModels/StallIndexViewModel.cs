using System.Globalization;

namespace DishFinder.ViewModels
{
    public class StallIndexViewModel
    {
        public string? SearchQuery { get; set; }
        public string SortBy { get; set; } = "relevance";
        public string PriceSort { get; set; } = "";
        public string? SelectedLocation { get; set; }
        public List<int> SelectedCuisines { get; set; } = new();
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }

        public IReadOnlyList<string> AvailableLocations { get; set; } = Array.Empty<string>();
        public List<CuisineOptionViewModel> AvailableCuisines { get; set; } = new();
        public List<StallListItemViewModel> Stalls { get; set; } = new();

        // Counts only controls inside the Filters panel (searchQuery is tracked separately)
        public int ActiveFilterCount =>
            (!string.Equals(SortBy, "relevance", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            + (!string.IsNullOrEmpty(PriceSort) ? 1 : 0)
            + (!string.IsNullOrWhiteSpace(SelectedLocation) ? 1 : 0)
            + (SelectedCuisines.Count > 0 ? 1 : 0)
            + (MinPrice.HasValue || MaxPrice.HasValue ? 1 : 0);

        public bool HasActiveFilters => ActiveFilterCount > 0;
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
        public string? ImageUrl { get; set; }
        public decimal? StartingPrice { get; set; }
        public TimeOnly? OpeningTime { get; set; }
        public TimeOnly? ClosingTime { get; set; }
        public string? OperatingDays { get; set; }

        public string? FormattedOpeningHours => FormatSchedule(OperatingDays, OpeningTime, ClosingTime);

        private static string? FormatSchedule(string? operatingDays, TimeOnly? openingTime, TimeOnly? closingTime)
        {
            var daysText = FormatDays(operatingDays);
            string? timeText = openingTime.HasValue && closingTime.HasValue
                ? $"{openingTime.Value.ToString("h:mm tt", CultureInfo.InvariantCulture)} – {closingTime.Value.ToString("h:mm tt", CultureInfo.InvariantCulture)}"
                : null;

            if (daysText != null && timeText != null)
            {
                return $"{daysText} • {timeText}";
            }

            return daysText ?? timeText;
        }

        private static string? FormatDays(string? storedDays)
        {
            if (string.IsNullOrWhiteSpace(storedDays))
            {
                return null;
            }

            var chosen = storedDays
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var indices = StallFormViewModel.AllDays
                .Select((day, index) => (day, index))
                .Where(item => chosen.Contains(item.day))
                .Select(item => item.index)
                .ToList();

            if (indices.Count == 0)
            {
                return null;
            }

            if (indices.Count == StallFormViewModel.AllDays.Length)
            {
                return "Daily";
            }

            // Collapse runs of 3+ consecutive days into ranges (e.g. Mon–Fri)
            var parts = new List<string>();
            var start = 0;
            while (start < indices.Count)
            {
                var end = start;
                while (end + 1 < indices.Count && indices[end + 1] == indices[end] + 1)
                {
                    end++;
                }

                var runLength = end - start + 1;
                if (runLength >= 3)
                {
                    parts.Add($"{StallFormViewModel.AllDays[indices[start]]}–{StallFormViewModel.AllDays[indices[end]]}");
                }
                else
                {
                    for (var i = start; i <= end; i++)
                    {
                        parts.Add(StallFormViewModel.AllDays[indices[i]]);
                    }
                }

                start = end + 1;
            }

            return string.Join(", ", parts);
        }
    }
}
