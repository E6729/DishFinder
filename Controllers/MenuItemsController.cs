using DishFinder.Services;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

[Authorize(Roles = "Vendor,Admin")]
public class MenuItemsController : Controller
{
    private readonly IMenuItemService _menuItemService;

    public MenuItemsController(IMenuItemService menuItemService)
    {
        _menuItemService = menuItemService;
    }

    // GET: MENUITEMS
    [AllowAnonymous]
    public async Task<IActionResult> Index(
        string? searchQuery,
        string? sortBy,
        bool availableOnly,
        string? location,
        List<int>? selectedCuisines,
        decimal? minPrice,
        decimal? maxPrice)
    {
        var filter = new MenuItemFilterRequest(
            searchQuery,
            sortBy,
            availableOnly,
            location,
            selectedCuisines,
            minPrice,
            maxPrice);

        var result = await _menuItemService.GetMenuItemsIndexAsync(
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

    // GET: MENUITEMS/Details/5
    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var result = await _menuItemService.GetMenuItemDetailsAsync(
            id.Value,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        return result.Status switch
        {
            MenuItemAccessStatus.NotFound => NotFound(),
            MenuItemAccessStatus.Forbidden => Forbid(),
            _ => View(result.Item)
        };
    }

    // GET: MENUITEMS/Create
    public async Task<IActionResult> Create()
    {
        var result = await _menuItemService.GetCreateFormAsync(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"));

        switch (result.Status)
        {
            case MenuItemCreateLoadStatus.NoStallsForAdmin:
                TempData["Error"] = result.ErrorMessage;
                return RedirectToAction("Create", "Stalls");
            case MenuItemCreateLoadStatus.VendorHasNoStall:
                TempData["Error"] = result.ErrorMessage;
                return RedirectToAction(nameof(Index));
            default:
                return View(result.Model);
        }
    }

    // POST: MENUITEMS/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MenuItemFormViewModel model)
    {
        var isAdmin = User.IsInRole("Admin");
        if (!isAdmin)
        {
            ModelState.Remove(nameof(model.StallId));
        }

        var result = await _menuItemService.CreateMenuItemAsync(
            model,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            isAdmin,
            User.IsInRole("Vendor"),
            ModelState.IsValid);

        switch (result.Outcome)
        {
            case MenuItemMutationOutcome.Forbidden:
                return Forbid();
            case MenuItemMutationOutcome.VendorHasNoStall:
                TempData["Error"] = result.Message;
                return RedirectToAction(nameof(Index));
            case MenuItemMutationOutcome.Succeeded:
                TempData["Success"] = result.Message;
                return RedirectToAction(nameof(Index));
            case MenuItemMutationOutcome.Failed:
                ModelState.AddModelError(string.Empty, result.Message ?? "Unable to save menu item.");
                return View(model);
            default:
                if (!string.IsNullOrEmpty(result.ValidationField) && !string.IsNullOrEmpty(result.Message))
                {
                    ModelState.AddModelError(result.ValidationField, result.Message);
                }
                return View(model);
        }
    }

    // GET: MENUITEMS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var result = await _menuItemService.GetEditFormAsync(
            id.Value,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        return result.Status switch
        {
            MenuItemAccessStatus.NotFound => NotFound(),
            MenuItemAccessStatus.Forbidden => Forbid(),
            _ => View(result.Model)
        };
    }

    // POST: MENUITEMS/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, MenuItemFormViewModel model)
    {
        if (id == null || id != model.Id)
        {
            return NotFound();
        }

        var isAdmin = User.IsInRole("Admin");
        if (!isAdmin)
        {
            ModelState.Remove(nameof(model.StallId));
        }

        var result = await _menuItemService.UpdateMenuItemAsync(
            id.Value,
            model,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            isAdmin,
            User.IsInRole("Vendor"),
            ModelState.IsValid);

        switch (result.Outcome)
        {
            case MenuItemMutationOutcome.NotFound:
                return NotFound();
            case MenuItemMutationOutcome.Forbidden:
                return Forbid();
            case MenuItemMutationOutcome.Succeeded:
                TempData["Success"] = result.Message;
                return RedirectToAction(nameof(Index));
            case MenuItemMutationOutcome.Failed:
                ModelState.AddModelError(string.Empty, result.Message ?? "Unable to save menu item.");
                return View(model);
            default:
                if (!string.IsNullOrEmpty(result.ValidationField) && !string.IsNullOrEmpty(result.Message))
                {
                    ModelState.AddModelError(result.ValidationField, result.Message);
                }
                return View(model);
        }
    }

    // POST: MENUITEMS/ToggleAvailability/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAvailability(int id, string? returnUrl = null)
    {
        var result = await _menuItemService.ToggleAvailabilityAsync(
            id,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        switch (result.Outcome)
        {
            case MenuItemMutationOutcome.NotFound:
                return NotFound();
            case MenuItemMutationOutcome.Forbidden:
                return Forbid();
            case MenuItemMutationOutcome.Failed:
                TempData["Error"] = result.Message;
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return LocalRedirect(returnUrl);
                }
                return RedirectToAction(nameof(Index));
            default:
                TempData["Success"] = result.Message;
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return LocalRedirect(returnUrl);
                }
                return RedirectToAction(nameof(Index));
        }
    }

    // GET: MENUITEMS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var result = await _menuItemService.GetMenuItemForDeleteAsync(
            id.Value,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        return result.Status switch
        {
            MenuItemAccessStatus.NotFound => NotFound(),
            MenuItemAccessStatus.Forbidden => Forbid(),
            _ => View(result.Item)
        };
    }

    // POST: MENUITEMS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var result = await _menuItemService.DeleteMenuItemAsync(
            id.Value,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            User.IsInRole("Admin"),
            User.IsInRole("Vendor"));

        switch (result.Outcome)
        {
            case MenuItemDeleteOutcome.NotFound:
                return NotFound();
            case MenuItemDeleteOutcome.Forbidden:
                return Forbid();
            case MenuItemDeleteOutcome.HasExistingOrders:
            case MenuItemDeleteOutcome.Failed:
                TempData["Error"] = result.Message;
                return RedirectToAction(nameof(Index));
            default:
                TempData["Success"] = result.Message;
                return RedirectToAction(nameof(Index));
        }
    }
}
