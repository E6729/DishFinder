using DishFinder.Services;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DishFinder.Controllers;

public class ReviewsController : Controller
{
    private readonly IReviewService _reviewService;

    public ReviewsController(IReviewService reviewService)
    {
        _reviewService = reviewService;
    }

    private bool IsAjaxRequest() =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ForStall(int stallId, string? sort = "newest")
    {
        var result = await _reviewService.GetStallReviewsAsync(
            stallId,
            sort,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        if (result.Outcome != ReviewAccessOutcome.Found || result.Model == null)
        {
            return NotFound();
        }

        return PartialView("_ReviewsModalContent", result.Model);
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Form(int stallId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        var result = await _reviewService.GetReviewFormAsync(
            stallId,
            userId,
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        return result.Outcome switch
        {
            ReviewAccessOutcome.NotFound => NotFound(),
            ReviewAccessOutcome.Forbidden => Forbid(),
            ReviewAccessOutcome.NotEligible => StatusCode(StatusCodes.Status403Forbidden, "Only customers with a completed order from this stall can leave a review."),
            _ => PartialView("_ReviewFormModalContent", result.Model!)
        };
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ReviewFormViewModel model)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        // Clear attribute-level errors so ReviewService emits a single consistent message per field (including whitespace trimming)
        ModelState.Clear();

        var result = await _reviewService.SaveReviewAsync(
            model,
            userId,
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        var redirectUrl = Url.Action("Details", "Stalls", new { id = model.StallId }) ?? "/";

        switch (result.Outcome)
        {
            case ReviewSaveOutcome.NotFound:
                return NotFound();
            case ReviewSaveOutcome.Forbidden:
                return Forbid();
            case ReviewSaveOutcome.NotEligible:
                if (IsAjaxRequest())
                {
                    return StatusCode(StatusCodes.Status403Forbidden);
                }
                TempData["Error"] = "Only customers with a completed order from this stall can leave a review.";
                return Redirect(redirectUrl);
            case ReviewSaveOutcome.ValidationFailed:
                if (result.ValidationErrors != null)
                {
                    foreach (var error in result.ValidationErrors)
                    {
                        ModelState.AddModelError(error.Field, error.Message);
                    }
                }
                if (IsAjaxRequest())
                {
                    Response.StatusCode = StatusCodes.Status400BadRequest;
                    return PartialView("_ReviewFormModalContent", model);
                }
                TempData["Error"] = result.ValidationErrors?.FirstOrDefault()?.Message ?? "Please check your review and try again.";
                return Redirect(redirectUrl);
            default:
                TempData["Success"] = result.IsEdit
                    ? "Your review was updated."
                    : "Thanks for leaving a review!";
                if (IsAjaxRequest())
                {
                    return Json(new { ok = true, redirectUrl });
                }
                return Redirect(redirectUrl);
        }
    }
}
