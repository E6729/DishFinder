using DishFinder.Services;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

[Authorize(Roles = "Admin,Vendor")]
public class StallsController : Controller
{
    private readonly IStallService _stallService;
    private readonly IReviewService _reviewService;

    public StallsController(IStallService stallService, IReviewService reviewService)
    {
        _stallService = stallService;
        _reviewService = reviewService;
    }

    private void ApplyValidationErrors(IReadOnlyList<StallValidationError>? errors)
    {
        if (errors == null) return;
        foreach (var error in errors)
        {
            ModelState.AddModelError(error.Field, error.Message);
        }
    }

    [AllowAnonymous]
    // GET: STALLS
    public async Task<IActionResult> Index(
        string? searchQuery,
        string? sortBy,
        string? location,
        List<int>? selectedCuisines,
        decimal? minPrice,
        decimal? maxPrice,
        string? priceSort = null)
    {
        var filter = new StallFilterRequest(searchQuery, sortBy, location, selectedCuisines, minPrice, maxPrice, priceSort);
        var result = await _stallService.GetStallsIndexAsync(
            filter,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        if (result.VendorHasNoStall)
        {
            ViewData["VendorHasNoStall"] = true;
        }

        return View(result.ViewModel);
    }

    // GET: STALLS/Manage
    [Authorize(Roles = "Vendor,Admin")]
    public async Task<IActionResult> Manage()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        var model = await _stallService.GetManagedStallsAsync(userId);
        return View(model);
    }

    // GET: STALLS/Dashboard/5
    [Authorize(Roles = "Vendor,Admin")]
    public async Task<IActionResult> Dashboard(int? id, string? tab = "menu")
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id == null)
        {
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            // If a merchant opens /Stalls/Dashboard?tab=orders directly, jump straight to their
            // stall when they own exactly one; otherwise let them pick a stall.
            var managed = await _stallService.GetManagedStallsAsync(userId);
            if (managed.Stalls.Count == 1)
            {
                return RedirectToAction(nameof(Dashboard), new { id = managed.Stalls[0].Id, tab });
            }

            return RedirectToAction(nameof(Manage));
        }

        var result = await _stallService.GetStallDashboardAsync(
            id.Value,
            tab,
            userId,
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        return result.Status switch
        {
            StallAccessStatus.NotFound => NotFound(),
            StallAccessStatus.Forbidden => Forbid(),
            _ => View(result.Model)
        };
    }

    // GET: STALLS/Details/5
    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var isAdmin = User.IsInRole("Admin");
        var isVendor = User.IsInRole("Vendor");

        var result = await _stallService.GetStallDetailsAsync(
            id.Value,
            userId,
            isAdmin,
            isVendor);

        if (result.Status == StallAccessStatus.Found && result.Stall != null)
        {
            var eligibility = await _reviewService.GetReviewEligibilityAsync(id.Value, userId, isAdmin, isVendor);
            ViewData["CanReview"] = eligibility.CanReview;
            ViewData["HasExistingReview"] = eligibility.HasExistingReview;
        }

        return result.Status switch
        {
            StallAccessStatus.NotFound => NotFound(),
            StallAccessStatus.Forbidden => Forbid(),
            _ => View(result.Stall)
        };
    }

    // GET: STALLS/Create
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create()
    {
        var model = new StallFormViewModel();
        await _stallService.PopulateFormOptionsAsync(model, isAdmin: true);
        return View(model);
    }

    // POST: STALLS/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(StallFormViewModel model)
    {
        var result = await _stallService.CreateStallAsync(model, ModelState.IsValid);
        if (result.Outcome == StallMutationOutcome.Succeeded)
        {
            TempData["Success"] = $"Stall \"{model.Name}\" was created.";
            return RedirectToAction(nameof(Index));
        }

        ApplyValidationErrors(result.ValidationErrors);
        await _stallService.PopulateFormOptionsAsync(model, isAdmin: true);
        return View(model);
    }

    // GET: STALLS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var result = await _stallService.GetStallForEditAsync(
            id.Value,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        return result.Status switch
        {
            StallAccessStatus.NotFound => NotFound(),
            StallAccessStatus.Forbidden => Forbid(),
            _ => View(result.Model)
        };
    }

    // POST: STALLS/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, StallFormViewModel model, string? returnUrl = null)
    {
        if (id == null || id != model.Id) return NotFound();

        var isAdmin = User.IsInRole("Admin");
        if (!isAdmin)
        {
            ModelState.Remove(nameof(model.StallNumber));
            ModelState.Remove(nameof(model.Location));
            ModelState.Remove(nameof(model.OwnerId));
        }

        var result = await _stallService.UpdateStallAsync(
            id.Value,
            model,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            isAdmin,
            User.IsInRole("Vendor"),
            ModelState.IsValid);

        switch (result.Outcome)
        {
            case StallMutationOutcome.NotFound:
                return NotFound();
            case StallMutationOutcome.Forbidden:
                return Forbid();
            case StallMutationOutcome.Succeeded:
                TempData["Success"] = $"Stall \"{model.Name}\" was updated.";
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return LocalRedirect(returnUrl);
                }
                return RedirectToAction(nameof(Index));
            default:
                ApplyValidationErrors(result.ValidationErrors);
                await _stallService.PopulateFormOptionsAsync(model, isAdmin);
                return View(model);
        }
    }

    // GET: STALLS/Delete/5
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var result = await _stallService.GetStallForDeleteAsync(
            id.Value,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        return result.Status switch
        {
            StallAccessStatus.NotFound => NotFound(),
            StallAccessStatus.Forbidden => Forbid(),
            _ => View(result.Stall)
        };
    }

    // POST: STALLS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var result = await _stallService.DeleteStallAsync(
            id.Value,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        switch (result.Outcome)
        {
            case StallDeleteOutcome.NotFound:
                return NotFound();
            case StallDeleteOutcome.Forbidden:
                return Forbid();
            case StallDeleteOutcome.Failed:
                TempData["Error"] = result.Message;
                return RedirectToAction(nameof(Index));
            default:
                TempData["Success"] = result.Message;
                return RedirectToAction(nameof(Index));
        }
    }
}
