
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

    private async Task PopulateFormOptionsAsync(StallFormViewModel model)
    {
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
         string? searchQuery,
        string? sortBy,
        List<int>? selectedCuisines,
        decimal? minPrice,
        decimal? maxPrice)
    {
        var normalizedSort = sortBy?.ToLowerInvariant() switch
        {
            "top-rated" => "top-rated",
            "name" => "name",
            _ => "relevance"
        };

        var selected = (selectedCuisines ?? new List<int>())
            .Distinct()
            .ToList();

        IQueryable<Stall> query = _context.Stalls.AsNoTracking().Where(s => s.IsActive);

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var term = searchQuery.Trim();
            query = query.Where(s =>
                s.Name.Contains(term) ||
                s.Description.Contains(term) ||
                s.Location.Contains(term) ||
                s.MenuItems.Any(m => m.Name.Contains(term)) // Searches within the stall's foods!
            );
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
            SearchQuery = searchQuery,
            SortBy = normalizedSort,
            SelectedCuisines = selected,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            AvailableCuisines = availableCuisines,
            Stalls = await projected.ToListAsync()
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

        return View(stall);
    }

    // GET: STALLS/Create
    public async Task<IActionResult> Create()
    {
        var model = new StallFormViewModel();
        await PopulateFormOptionsAsync(model);
        return View(model);
    }

    // POST: STALLS/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StallFormViewModel model)
    {
        if (model.CuisineId.HasValue && !await _context.Cuisines.AnyAsync(c => c.Id == model.CuisineId.Value))
        {
            ModelState.AddModelError(nameof(model.CuisineId), "Selected cuisine does not exist.");
        }

        string? ownerId;
        if (User.IsInRole("Admin"))
        {
            ownerId = string.IsNullOrWhiteSpace(model.OwnerId) ? null : model.OwnerId;
            if (ownerId != null)
            {
                var owner = await _userManager.FindByIdAsync(ownerId);
                if (owner == null || !await _userManager.IsInRoleAsync(owner, "Vendor"))
                {
                    ModelState.AddModelError(nameof(model.OwnerId), "Selected merchant does not exist.");
                }
            }
        }
        else
        {
            ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        if (ModelState.IsValid)
        {
            var stall = new Stall
            {
                Name = model.Name,
                Description = model.Description,
                Location = model.Location,
                CuisineId = model.CuisineId,
                OwnerId = ownerId
            };
            if (model.ImageFile != null && model.ImageFile.Length > 0)
            {
                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(model.ImageFile.FileName);
                var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "stalls");
                Directory.CreateDirectory(folderPath); // Safety net

                var filePath = Path.Combine(folderPath, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.ImageFile.CopyToAsync(stream);
                }
                stall.ImageUrl = "/images/stalls/" + fileName;
            }
            _context.Add(stall);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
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

        if (User.IsInRole("Admin") && !string.IsNullOrWhiteSpace(model.OwnerId))
        {
            var owner = await _userManager.FindByIdAsync(model.OwnerId);
            if (owner == null || !await _userManager.IsInRoleAsync(owner, "Vendor"))
            {
                ModelState.AddModelError(nameof(model.OwnerId), "Selected merchant does not exist.");
            }
        }

        if (ModelState.IsValid)
        {
            existing.Name = model.Name;
            existing.Description = model.Description;
            existing.Location = model.Location;
            existing.CuisineId = model.CuisineId;
            if (User.IsInRole("Admin"))
            {
                existing.OwnerId = string.IsNullOrWhiteSpace(model.OwnerId) ? null : model.OwnerId;
            }
            if (model.ImageFile != null && model.ImageFile.Length > 0)
            {
                // 1. Delete the old image if it exists
                if (!string.IsNullOrEmpty(existing.ImageUrl))
                {
                    var oldImagePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", existing.ImageUrl.TrimStart('/'));
                    if (System.IO.File.Exists(oldImagePath))
                    {
                        System.IO.File.Delete(oldImagePath);
                    }
                }

                // 2. Save the new image
                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(model.ImageFile.FileName);
                var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "stalls");
                Directory.CreateDirectory(folderPath);

                var filePath = Path.Combine(folderPath, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.ImageFile.CopyToAsync(stream);
                }

                // 3. Update the database path
                existing.ImageUrl = "/images/stalls/" + fileName;
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Details), new { id = existing.Id });
        }

        await PopulateFormOptionsAsync(model);
        return View(model);
    }

    // GET: STALLS/Delete/5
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
