using DishFinder.ViewModels;

namespace DishFinder.Services;

public interface IReviewService
{
    Task<StallReviewEligibility> GetReviewEligibilityAsync(int stallId, string? userId, bool isAdmin, bool isVendor);
    Task<StallReviewsLoadResult> GetStallReviewsAsync(int stallId, string? sortBy, string? currentUserId, bool isAdmin, bool isVendor);
    Task<ReviewFormLoadResult> GetReviewFormAsync(int stallId, string userId, bool isAdmin, bool isVendor);
    Task<ReviewSaveResult> SaveReviewAsync(ReviewFormViewModel model, string userId, bool isAdmin, bool isVendor);
}

public sealed record StallReviewEligibility(
    bool CanReview,
    bool HasExistingReview);

public enum ReviewAccessOutcome
{
    Found,
    NotFound,
    Forbidden,
    NotEligible
}

public sealed record StallReviewsLoadResult(
    ReviewAccessOutcome Outcome,
    StallReviewsModalViewModel? Model = null);

public sealed record ReviewFormLoadResult(
    ReviewAccessOutcome Outcome,
    ReviewFormViewModel? Model = null);

public enum ReviewSaveOutcome
{
    Succeeded,
    NotFound,
    Forbidden,
    NotEligible,
    ValidationFailed
}

public sealed record ReviewValidationError(string Field, string Message);

public sealed record ReviewSaveResult(
    ReviewSaveOutcome Outcome,
    bool IsEdit = false,
    IReadOnlyList<ReviewValidationError>? ValidationErrors = null);
