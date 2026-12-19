using System.ComponentModel.DataAnnotations;

namespace DishFinder.ViewModels;

public class StallReviewsModalViewModel
{
    public int StallId { get; set; }
    public string StallName { get; set; } = "";
    public double? AverageRating { get; set; }
    public int TotalReviews { get; set; }
    public string SortBy { get; set; } = "newest";
    public int[] StarCounts { get; set; } = new int[6]; // indexed 1..5
    public List<ReviewListItemViewModel> Reviews { get; set; } = new();

    public int GetStarCount(int stars) => stars is >= 1 and <= 5 ? StarCounts[stars] : 0;

    public int GetStarPercent(int stars) =>
        TotalReviews > 0 ? (int)Math.Round(GetStarCount(stars) * 100.0 / TotalReviews) : 0;
}

public class ReviewListItemViewModel
{
    public int Id { get; set; }
    public string ReviewerName { get; set; } = "Customer";
    public int Rating { get; set; }
    public string Comment { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool IsCurrentUser { get; set; }
}

public class ReviewFormViewModel
{
    public int StallId { get; set; }
    public string StallName { get; set; } = "";
    public bool IsEdit { get; set; }

    [Required(ErrorMessage = "Please select a rating.")]
    [Range(1, 5, ErrorMessage = "Please select a rating from 1 to 5 stars.")]
    public int Rating { get; set; }

    [Required(ErrorMessage = "Please enter a review comment.")]
    [StringLength(500, MinimumLength = 3, ErrorMessage = "Comment must be between 3 and 500 characters.")]
    public string Comment { get; set; } = "";
}
