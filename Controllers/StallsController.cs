
using DishFinder.Data;
using DishFinder.Extensions;
using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

[Authorize(Roles = "Admin,Vendor")]
public class StallsController : Controller
{
    private readonly DishFinderDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public StallsController(DishFinderDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    private static string? NormalizeStallNumber(string? stallNumber)
    {
        var trimmed = stallNumber?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.ToUpperInvariant();
    }

    private static (int HasNumber, int NumericPart, string Suffix, string Raw) GetStallNumberSortKey(string? stallNumber)
    {
        if (string.IsNullOrWhiteSpace(stallNumber))
        {
            return (1, int.MaxValue, "", "");
        }

        var trimmed = stallNumber.Trim();
        var i = 0;
        while (i < trimmed.Length && char.IsDigit(trimmed[i]))
        {
            i++;
        }

        if (i > 0 && int.TryParse(trimmed[..i], out var number))
        {
            return (0, number, trimmed[i..].ToUpperInvariant(), trimmed.ToUpperInvariant());
        }

        return (0, int.MaxValue, trimmed.ToUpperInvariant(), trimmed.ToUpperInvariant());
    }

    private async Task PopulateFormOptionsAsync(StallFormViewModel model)
    {
        model.LocationOptions = StallLocation.All.Select(loc => new SelectListItem
        {
            Value = loc,
            Text = loc,
            Selected = string.Equals(loc, model.Location, StringComparison.Ordinal)
        }).ToList();

        var cuisines = await _context.Cuisines
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .ToListAsync();
        model.CuisineOptions = cuisines.Select(c => new SelectListItem
        {
            Value = c.Id.ToString(),
            Text = c.Name,
            Selected = c.Id == model.CuisineId
        }).ToList();

        if (User.IsInRole("Admin"))
        {
            var vendors = await _userManager.GetUsersInRoleAsync("Vendor");
            model.OwnerOptions = vendors
                .OrderBy(u => u.Email)
                .Select(u => new SelectListItem
                {
                    Value = u.Id,
                    Text = string.IsNullOrWhiteSpace(u.FullName) ? (u.Email ?? u.UserName ?? u.Id) : $"{u.FullName} ({u.Email})",
                    Selected = u.Id == model.OwnerId
                })
                .ToList();
        }
    }

    [AllowAnonymous]
    // GET: STALLS
    public async Task<IActionResult> Index(
        string? sortBy,
        string? stallNumber,
        string? location,
        List<int>? selectedCuisines,
        decimal? minPrice,
        decimal? maxPrice)
    {
        var normalizedSort = sortBy?.ToLowerInvariant() switch
        {
            "top-rated" => "top-rated",
            "name" => "name",
            "stall-number" => "stall-number",
            _ => "relevance"
        };

        var normalizedStallNumber = NormalizeStallNumber(stallNumber);
        var normalizedLocation = StallLocation.All.FirstOrDefault(l =>
            string.Equals(l, location?.Trim(), StringComparison.OrdinalIgnoreCase));

        var selected = (selectedCuisines ?? new List<int>())
            .Distinct()
            .ToList();

        IQueryable<Stall> query = _context.Stalls.AsNoTracking().Where(s => s.IsActive);

        if (User.IsInRole("Vendor") && !User.IsInRole("Admin"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var hasAssignedStall = !string.IsNullOrEmpty(userId)
                && await _context.Stalls.AsNoTracking().AnyAsync(s => s.IsActive && s.OwnerId == userId);
            ViewData["VendorHasNoStall"] = !hasAssignedStall;
            query = query.Where(s => s.OwnerId == userId);
        }

        if (normalizedStallNumber != null)
        {
            query = query.Where(s => s.StallNumber != null && s.StallNumber.ToUpper() == normalizedStallNumber);
        }

        if (normalizedLocation != null)
        {
            query = query.Where(s => s.Location == normalizedLocation);
        }

        if (selected.Count > 0)
        {
            query = query.Where(s => s.CuisineId.HasValue && selected.Contains(s.CuisineId.Value));
        }

        if (minPrice.HasValue && minPrice.Value < 0)
        {
            minPrice = 0;
        }
        if (maxPrice.HasValue && maxPrice.Value < 0)
        {
            maxPrice = 0;
        }
        if (minPrice.HasValue && maxPrice.HasValue && minPrice.Value > maxPrice.Value)
        {
            (minPrice, maxPrice) = (maxPrice, minPrice);
        }

        if (minPrice.HasValue || maxPrice.HasValue)
        {
            query = query.Where(s => s.MenuItems.Any(m =>
                m.IsAvailable &&
                (!minPrice.HasValue || m.Price >= minPrice.Value) &&
                (!maxPrice.HasValue || m.Price <= maxPrice.Value)));
        }

        var projected = query.Select(s => new StallListItemViewModel
        {
            Id = s.Id,
            Name = s.Name,
            Description = s.Description,
            StallNumber = s.StallNumber,
            Location = s.Location,
            CuisineName = s.Cuisine != null ? s.Cuisine.Name : null,
            OwnerId = s.OwnerId,
            AverageRating = s.MenuItems
                .SelectMany(m => m.Reviews)
                .Average(r => (double?)r.Rating),
            ReviewCount = s.MenuItems
                .SelectMany(m => m.Reviews)
                .Count()
        });

        List<StallListItemViewModel> stalls;
        if (normalizedSort == "stall-number")
        {
            var rawStalls = await projected.ToListAsync();
            stalls = rawStalls
                .OrderBy(s => GetStallNumberSortKey(s.StallNumber))
                .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        else
        {
            projected = normalizedSort switch
            {
                "top-rated" => projected
                    .OrderBy(s => s.AverageRating == null ? 1 : 0)
                    .ThenByDescending(s => s.AverageRating)
                    .ThenByDescending(s => s.ReviewCount)
                    .ThenBy(s => s.Name),
                "name" => projected
                    .OrderBy(s => s.Name)
                    .ThenBy(s => s.Id),
                _ => projected
                    .OrderBy(s => s.Id)
                    .ThenBy(s => s.Name)
            };
            stalls = await projected.ToListAsync();
        }

        var availableCuisines = await _context.Cuisines
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => new CuisineOptionViewModel
            {
                Id = c.Id,
                Name = c.Name
            })
            .ToListAsync();

        var viewModel = new StallIndexViewModel
        {
            SortBy = normalizedSort,
            StallNumber = normalizedStallNumber,
            SelectedLocation = normalizedLocation,
            SelectedCuisines = selected,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            AvailableLocations = StallLocation.All,
            AvailableCuisines = availableCuisines,
            Stalls = stalls
        };

        return View(viewModel);
    }

    // GET: STALLS/Details/5
    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var stall = await _context.Stalls
            .Include(stall => stall.MenuItems)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (stall == null || (!stall.IsActive && !User.CanManage(stall.OwnerId)))
        {
            return NotFound();
        }
        if (User.IsInRole("Vendor") && !User.IsInRole("Admin") && !User.CanManage(stall.OwnerId))
        {
            return Forbid();
        }

        return View(stall);
    }

    // GET: STALLS/Create
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create()
    {
        var model = new StallFormViewModel();
        await PopulateFormOptionsAsync(model);
        return View(model);
    }

    // POST: STALLS/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(StallFormViewModel model)
    {
        model.StallNumber = NormalizeStallNumber(model.StallNumber);
        model.Location = string.IsNullOrWhiteSpace(model.Location) ? null : model.Location.Trim();

        if (model.Location != null && !StallLocation.All.Contains(model.Location, StringComparer.Ordinal))
        {
            ModelState.AddModelError(nameof(model.Location), "Please select a valid location.");
        }

        if (model.StallNumber != null)
        {
            var duplicateNumber = await _context.Stalls
                .AsNoTracking()
                .AnyAsync(s => s.IsActive && s.StallNumber == model.StallNumber);
            if (duplicateNumber)
            {
                ModelState.AddModelError(nameof(model.StallNumber), $"Stall number \"{model.StallNumber}\" is already in use by an active stall.");
            }
        }

        if (model.CuisineId.HasValue && !await _context.Cuisines.AnyAsync(c => c.Id == model.CuisineId.Value))
        {
            ModelState.AddModelError(nameof(model.CuisineId), "Selected cuisine does not exist.");
        }

        var ownerId = string.IsNullOrWhiteSpace(model.OwnerId) ? null : model.OwnerId;
        if (ownerId != null)
        {
            var owner = await _userManager.FindByIdAsync(ownerId);
            if (owner == null || !await _userManager.IsInRoleAsync(owner, "Vendor"))
            {
                ModelState.AddModelError(nameof(model.OwnerId), "Selected merchant does not exist.");
            }
        }

        if (ModelState.IsValid)
        {
            var stall = new Stall
            {
                Name = model.Name,
                Description = model.Description,
                StallNumber = model.StallNumber,
                Location = model.Location,
                CuisineId = model.CuisineId,
                OwnerId = ownerId
            };
            _context.Add(stall);
            try
            {
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(model.StallNumber), "Unable to save stall. The stall number may already be in use.");
            }
        }

        await PopulateFormOptionsAsync(model);
        return View(model);
    }

    // GET: STALLS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var stall = await _context.Stalls.FindAsync(id);
        if (stall == null || !stall.IsActive) return NotFound();
        if (!User.CanManage(stall.OwnerId)) return Forbid();//forbid if user is not the stall owner.

        var model = new StallFormViewModel
        {
            Id = stall.Id,
            Name = stall.Name,
            Description = stall.Description,
            StallNumber = stall.StallNumber,
            Location = stall.Location,
            CuisineId = stall.CuisineId,
            OwnerId = stall.OwnerId
        };
        await PopulateFormOptionsAsync(model);
        return View(model);
    }

    // POST: STALLS/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, StallFormViewModel model)
    {
        if (id == null || id != model.Id) return NotFound();

        var existing = await _context.Stalls.FindAsync(id);
        if (existing == null || !existing.IsActive) return NotFound();
        // owner check -> Forbid()
        if (!User.CanManage(existing.OwnerId)) return Forbid();

        if (model.CuisineId.HasValue && !await _context.Cuisines.AnyAsync(c => c.Id == model.CuisineId.Value))
        {
            ModelState.AddModelError(nameof(model.CuisineId), "Selected cuisine does not exist.");
        }

        if (User.IsInRole("Admin"))
        {
            model.StallNumber = NormalizeStallNumber(model.StallNumber);
            model.Location = string.IsNullOrWhiteSpace(model.Location) ? null : model.Location.Trim();

            if (model.Location != null && !StallLocation.All.Contains(model.Location, StringComparer.Ordinal))
            {
                ModelState.AddModelError(nameof(model.Location), "Please select a valid location.");
            }

            if (model.StallNumber != null)
            {
                var duplicateNumber = await _context.Stalls
                    .AsNoTracking()
                    .AnyAsync(s => s.IsActive && s.Id != existing.Id && s.StallNumber == model.StallNumber);
                if (duplicateNumber)
                {
                    ModelState.AddModelError(nameof(model.StallNumber), $"Stall number \"{model.StallNumber}\" is already in use by an active stall.");
                }
            }

            if (!string.IsNullOrWhiteSpace(model.OwnerId))
            {
                var owner = await _userManager.FindByIdAsync(model.OwnerId);
                if (owner == null || !await _userManager.IsInRoleAsync(owner, "Vendor"))
                {
                    ModelState.AddModelError(nameof(model.OwnerId), "Selected merchant does not exist.");
                }
            }
        }
        else
        {
            ModelState.Remove(nameof(model.StallNumber));
            ModelState.Remove(nameof(model.Location));
            ModelState.Remove(nameof(model.OwnerId));
            model.StallNumber = existing.StallNumber;
            model.Location = existing.Location;
            model.OwnerId = existing.OwnerId;
        }

        if (ModelState.IsValid)
        {
            existing.Name = model.Name;
            existing.Description = model.Description;
            existing.CuisineId = model.CuisineId;
            if (User.IsInRole("Admin"))
            {
                existing.StallNumber = model.StallNumber;
                existing.Location = model.Location;
                existing.OwnerId = string.IsNullOrWhiteSpace(model.OwnerId) ? null : model.OwnerId;
            }
            try
            {
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(model.StallNumber), "Unable to save stall. The stall number may already be in use.");
            }
        }

        await PopulateFormOptionsAsync(model);
        return View(model);
    }

    // GET: STALLS/Delete/5
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }
  
        var stall = await _context.Stalls
            .FirstOrDefaultAsync(m => m.Id == id);
        if (stall == null || !stall.IsActive)
        {
            return NotFound();
        }
        if (!User.CanManage(stall.OwnerId))
        {
            return Forbid();
        }

        return View(stall);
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

        var stall = await _context.Stalls
            .Include(s => s.MenuItems)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (stall == null || !stall.IsActive)
        {
            return NotFound();
        }
        if (!User.CanManage(stall.OwnerId))
        {
            return Forbid();
        }

        var menuItemIds = stall.MenuItems.Select(m => m.Id).ToList();
        var hasOrders = await _context.Orders.AnyAsync(o => o.StallId == stall.Id)
            || (menuItemIds.Count > 0 && await _context.OrderItems.AnyAsync(oi => oi.MenuItemId.HasValue && menuItemIds.Contains(oi.MenuItemId.Value)));

        if (hasOrders)
        {
            stall.IsActive = false;
            foreach (var item in stall.MenuItems)
            {
                item.IsAvailable = false;
            }
            TempData["Success"] = $"Stall \"{stall.Name}\" has existing orders and was deactivated so order history is preserved.";
        }
        else
        {
            if (stall.MenuItems.Count > 0)
            {
                _context.MenuItems.RemoveRange(stall.MenuItems);
            }
            _context.Stalls.Remove(stall);
            TempData["Success"] = $"Stall \"{stall.Name}\" was deleted.";
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }


    private bool StallExists(int? id)
    {
        return _context.Stalls.Any(e => e.Id == id);
    }
}
