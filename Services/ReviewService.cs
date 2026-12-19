using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Services;

public class ReviewService : IReviewService
{
    private readonly DishFinderDbContext _context;

    public ReviewService(DishFinderDbContext context)
    {
        _context = context;
    }

    private static bool CanManage(string? ownerId, string? userId, bool isAdmin, bool isVendor) =>
        isAdmin || (isVendor && !string.IsNullOrEmpty(userId) && ownerId == userId);

    private static string NormalizeSort(string? sortBy) => sortBy?.Trim().ToLowerInvariant() switch
    {
        "highest" => "highest",
        "lowest" => "lowest",
        _ => "newest"
    };

    public async Task<StallReviewEligibility> GetReviewEligibilityAsync(int stallId, string? userId, bool isAdmin, bool isVendor)
    {
        if (string.IsNullOrEmpty(userId) || isAdmin)
        {
            return new StallReviewEligibility(false, false);
        }

        var stall = await _context.Stalls
            .AsNoTracking()
            .Where(s => s.Id == stallId)
            .Select(s => new { s.IsActive, s.OwnerId })
            .FirstOrDefaultAsync();

        if (stall == null || !stall.IsActive || CanManage(stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new StallReviewEligibility(false, false);
        }

        var hasCompletedOrder = await _context.Orders
            .AsNoTracking()
            .AnyAsync(o => o.StallId == stallId
                && o.CustomerId == userId
                && o.Status == OrderStatus.Completed);

        if (!hasCompletedOrder)
        {
            return new StallReviewEligibility(false, false);
        }

        var hasExistingReview = await _context.Reviews
            .AsNoTracking()
            .AnyAsync(r => r.StallId == stallId && r.UserId == userId);

        return new StallReviewEligibility(true, hasExistingReview);
    }

    public async Task<StallReviewsLoadResult> GetStallReviewsAsync(int stallId, string? sortBy, string? currentUserId, bool isAdmin, bool isVendor)
    {
        var stall = await _context.Stalls
            .AsNoTracking()
            .Where(s => s.Id == stallId)
            .Select(s => new { s.Id, s.Name, s.IsActive, s.OwnerId })
            .FirstOrDefaultAsync();

        var canManage = stall != null && CanManage(stall.OwnerId, currentUserId, isAdmin, isVendor);
        if (stall == null || (!stall.IsActive && !canManage))
        {
            return new StallReviewsLoadResult(ReviewAccessOutcome.NotFound);
        }

        var normalizedSort = NormalizeSort(sortBy);

        var rawReviews = await _context.Reviews
            .AsNoTracking()
            .Where(r => r.StallId == stallId)
            .Select(r => new
            {
                r.Id,
                r.Rating,
                r.Comment,
                r.UserId,
                r.CreatedAt
            })
            .ToListAsync();

        var starCounts = new int[6];
        foreach (var r in rawReviews)
        {
            if (r.Rating is >= 1 and <= 5)
            {
                starCounts[r.Rating]++;
            }
        }

        var userIds = rawReviews
            .Where(r => !string.IsNullOrEmpty(r.UserId))
            .Select(r => r.UserId!)
            .Distinct()
            .ToList();

        var userNames = userIds.Count > 0
            ? await _context.Users
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(
                    u => u.Id,
                    u => !string.IsNullOrWhiteSpace(u.FirstName) ? u.FirstName.Trim() : "Customer")
            : new Dictionary<string, string>();

        var items = rawReviews.Select(r => new ReviewListItemViewModel
        {
            Id = r.Id,
            ReviewerName = !string.IsNullOrEmpty(r.UserId) && userNames.TryGetValue(r.UserId, out var name)
                ? name
                : "Customer",
            Rating = r.Rating,
            Comment = r.Comment ?? "",
            CreatedAt = r.CreatedAt,
            IsCurrentUser = !string.IsNullOrEmpty(currentUserId) && r.UserId == currentUserId
        });

        items = normalizedSort switch
        {
            "highest" => items.OrderByDescending(r => r.Rating).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id),
            "lowest" => items.OrderBy(r => r.Rating).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id),
            _ => items.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
        };

        var total = rawReviews.Count;
        var model = new StallReviewsModalViewModel
        {
            StallId = stall.Id,
            StallName = stall.Name,
            TotalReviews = total,
            AverageRating = total > 0 ? rawReviews.Average(r => (double)r.Rating) : null,
            SortBy = normalizedSort,
            StarCounts = starCounts,
            Reviews = items.ToList()
        };

        return new StallReviewsLoadResult(ReviewAccessOutcome.Found, model);
    }

    public async Task<ReviewFormLoadResult> GetReviewFormAsync(int stallId, string userId, bool isAdmin, bool isVendor)
    {
        var stall = await _context.Stalls
            .AsNoTracking()
            .Where(s => s.Id == stallId)
            .Select(s => new { s.Id, s.Name, s.IsActive, s.OwnerId })
            .FirstOrDefaultAsync();

        if (stall == null || !stall.IsActive)
        {
            return new ReviewFormLoadResult(ReviewAccessOutcome.NotFound);
        }

        if (CanManage(stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new ReviewFormLoadResult(ReviewAccessOutcome.Forbidden);
        }

        var hasCompletedOrder = await _context.Orders
            .AsNoTracking()
            .AnyAsync(o => o.StallId == stallId
                && o.CustomerId == userId
                && o.Status == OrderStatus.Completed);

        if (!hasCompletedOrder)
        {
            return new ReviewFormLoadResult(ReviewAccessOutcome.NotEligible);
        }

        var existing = await _context.Reviews
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.StallId == stallId && r.UserId == userId);

        var model = new ReviewFormViewModel
        {
            StallId = stall.Id,
            StallName = stall.Name,
            IsEdit = existing != null,
            Rating = existing?.Rating ?? 0,
            Comment = existing?.Comment ?? ""
        };

        return new ReviewFormLoadResult(ReviewAccessOutcome.Found, model);
    }

    public async Task<ReviewSaveResult> SaveReviewAsync(ReviewFormViewModel model, string userId, bool isAdmin, bool isVendor)
    {
        var stall = await _context.Stalls
            .AsNoTracking()
            .Where(s => s.Id == model.StallId)
            .Select(s => new { s.Id, s.Name, s.IsActive, s.OwnerId })
            .FirstOrDefaultAsync();

        if (stall == null || !stall.IsActive)
        {
            return new ReviewSaveResult(ReviewSaveOutcome.NotFound);
        }

        model.StallName = stall.Name;

        if (CanManage(stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new ReviewSaveResult(ReviewSaveOutcome.Forbidden);
        }

        var hasCompletedOrder = await _context.Orders
            .AsNoTracking()
            .AnyAsync(o => o.StallId == model.StallId
                && o.CustomerId == userId
                && o.Status == OrderStatus.Completed);

        if (!hasCompletedOrder)
        {
            return new ReviewSaveResult(ReviewSaveOutcome.NotEligible);
        }

        var existing = await _context.Reviews
            .FirstOrDefaultAsync(r => r.StallId == model.StallId && r.UserId == userId);
        model.IsEdit = existing != null;

        var errors = new List<ReviewValidationError>();
        if (model.Rating is < 1 or > 5)
        {
            errors.Add(new ReviewValidationError(nameof(model.Rating), "Please select a rating from 1 to 5 stars."));
        }

        var trimmedComment = (model.Comment ?? "").Trim();
        model.Comment = trimmedComment;
        if (string.IsNullOrEmpty(trimmedComment))
        {
            errors.Add(new ReviewValidationError(nameof(model.Comment), "Please enter a review comment."));
        }
        else if (trimmedComment.Length < 3 || trimmedComment.Length > 500)
        {
            errors.Add(new ReviewValidationError(nameof(model.Comment), "Comment must be between 3 and 500 characters."));
        }

        if (errors.Count > 0)
        {
            return new ReviewSaveResult(ReviewSaveOutcome.ValidationFailed, model.IsEdit, errors);
        }

        if (existing != null)
        {
            existing.Rating = model.Rating;
            existing.Comment = trimmedComment;
            existing.CreatedAt = DateTime.UtcNow;
        }
        else
        {
            _context.Reviews.Add(new Review
            {
                StallId = model.StallId,
                UserId = userId,
                Rating = model.Rating,
                Comment = trimmedComment,
                CreatedAt = DateTime.UtcNow
            });
        }

        try
        {
            await _context.SaveChangesAsync();
            return new ReviewSaveResult(ReviewSaveOutcome.Succeeded, IsEdit: existing != null);
        }
        catch (DbUpdateException)
        {
            return new ReviewSaveResult(
                ReviewSaveOutcome.ValidationFailed,
                model.IsEdit,
                new[] { new ReviewValidationError(string.Empty, "Unable to save your review right now. Please try again.") });
        }
    }
}
