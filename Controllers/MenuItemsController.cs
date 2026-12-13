
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using DishFinder.Extensions;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

[Authorize(Roles = "Vendor,Admin")]
public class MenuItemsController : Controller
{
    private readonly DishFinderDbContext _context;

    public MenuItemsController(DishFinderDbContext context)
    {
        _context = context;
    }

    private IQueryable<Stall> GetManageableStalls()//Helper for the dropdown menu.
    {
        // if the user is an Admin, return all active stalls
        if (User.IsInRole("Admin")) return _context.Stalls.Where(s => s.IsActive);
        //  otherwise only active stalls where OwnerId equals the current user's id
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return _context.Stalls.Where(s => s.IsActive && s.OwnerId == userId);
    }

    private async Task<List<SelectListItem>> GetManageableStallOptionsAsync(int? selectedStallId = null)
    {
        var stalls = await GetManageableStalls()
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .ToListAsync();
        return stalls.Select(s => new SelectListItem
        {
            Value = s.Id.ToString(),
            Text = s.Name,
            Selected = s.Id == selectedStallId
        }).ToList();
    }

    // GET: MENUITEMS
    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        IQueryable<MenuItem> query = _context.MenuItems
            .Include(m => m.Stall)
            .Where(m => m.Stall != null && m.Stall.IsActive);

        if (User.IsInRole("Vendor") && !User.IsInRole("Admin"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var hasAssignedStall = !string.IsNullOrEmpty(userId)
                && await _context.Stalls.AsNoTracking().AnyAsync(s => s.IsActive && s.OwnerId == userId);
            ViewData["VendorHasNoStall"] = !hasAssignedStall;
            query = query.Where(m => m.Stall!.OwnerId == userId);
        }

        var menuItems = await query.ToListAsync();
        return View(menuItems);
    }


    // GET: MENUITEMS/Details/5
    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var menuitem = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (menuitem == null || (menuitem.Stall != null && !menuitem.Stall.IsActive && !User.CanManage(menuitem.Stall.OwnerId)))
        {
            return NotFound();
        }
        if (User.IsInRole("Vendor") && !User.IsInRole("Admin") && !User.CanManage(menuitem.Stall?.OwnerId))
        {
            return Forbid();
        }

        return View(menuitem);
    }

    // GET: MENUITEMS/Create
    public async Task<IActionResult> Create()
    {
        if (User.IsInRole("Admin"))
        {
            var stallOptions = await GetManageableStallOptionsAsync();
            if (!stallOptions.Any())
            {
                TempData["Error"] = "You need to create a stall before adding menu items.";
                return RedirectToAction("Create", "Stalls");
            }
            return View(new MenuItemFormViewModel { StallOptions = stallOptions });
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var assignedStall = await _context.Stalls
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.IsActive && s.OwnerId == userId);

        if (assignedStall == null)
        {
            TempData["Error"] = "No stall assigned yet, please wait to be assigned.";
            return RedirectToAction(nameof(Index));
        }

        return View(new MenuItemFormViewModel
        {
            StallId = assignedStall.Id,
            AssignedStallName = assignedStall.Name
        });
    }

    // POST: MENUITEMS/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MenuItemFormViewModel model)
    {
        int? resolvedStallId;
        string? assignedStallName = null;

        if (User.IsInRole("Admin"))
        {
            if (model.StallId.HasValue)
            {
                var stall = await _context.Stalls.FindAsync(model.StallId.Value);
                if (stall == null || !stall.IsActive || !User.CanManage(stall.OwnerId))
                {
                    return Forbid();
                }
            }
            resolvedStallId = model.StallId;
        }
        else
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var assignedStall = await _context.Stalls
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.IsActive && s.OwnerId == userId);

            if (assignedStall == null)
            {
                TempData["Error"] = "No stall assigned yet, please wait to be assigned.";
                return RedirectToAction(nameof(Index));
            }

            // Never trust StallId from the form for Vendors
            ModelState.Remove(nameof(model.StallId));
            resolvedStallId = assignedStall.Id;
            assignedStallName = assignedStall.Name;
        }

        if (ModelState.IsValid)
        {
            var menuitem = new MenuItem
            {
                Name = model.Name,
                Price = model.Price,
                Description = model.Description,
                IsAvailable = model.IsAvailable,
                StallId = resolvedStallId
            };
            _context.Add(menuitem);
            await _context.SaveChangesAsync();
            TempData["Success"] = $"Menu item \"{menuitem.Name}\" was created.";
            return RedirectToAction(nameof(Index));
        }

        if (User.IsInRole("Admin"))
        {
            model.StallOptions = await GetManageableStallOptionsAsync(model.StallId);
        }
        else
        {
            model.AssignedStallName = assignedStallName;
        }
        return View(model);
    }

    // GET: MENUITEMS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var menuitem = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (menuitem == null || menuitem.Stall == null || !menuitem.Stall.IsActive)
        {
            return NotFound();
        }
        if (!User.CanManage(menuitem.Stall.OwnerId))
        {
            return Forbid();
        }

        var model = new MenuItemFormViewModel
        {
            Id = menuitem.Id,
            Name = menuitem.Name,
            Price = menuitem.Price,
            Description = menuitem.Description,
            IsAvailable = menuitem.IsAvailable,
            StallId = menuitem.StallId,
            AssignedStallName = menuitem.Stall.Name,
            StallOptions = User.IsInRole("Admin")
                ? await GetManageableStallOptionsAsync(menuitem.StallId)
                : Enumerable.Empty<SelectListItem>()
        };
        return View(model);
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
        var existing = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (existing == null || existing.Stall == null || !existing.Stall.IsActive)
        {
            return NotFound();
        }
        if (!User.CanManage(existing.Stall.OwnerId))
        {
            return Forbid();
        }

        if (User.IsInRole("Admin"))
        {
            if (model.StallId.HasValue)
            {
                var targetStall = await _context.Stalls.FindAsync(model.StallId.Value);
                if (targetStall == null || !targetStall.IsActive || !User.CanManage(targetStall.OwnerId)) return Forbid();
            }
        }
        else
        {
            // Never allow Vendors to change StallId from the form
            ModelState.Remove(nameof(model.StallId));
            model.StallId = existing.StallId;
        }

        if (ModelState.IsValid)
        {
            existing.Name = model.Name;
            existing.Price = model.Price;
            existing.Description = model.Description;
            existing.IsAvailable = model.IsAvailable;
            if (User.IsInRole("Admin"))
            {
                existing.StallId = model.StallId;
            }
            await _context.SaveChangesAsync();
            TempData["Success"] = $"Menu item \"{existing.Name}\" was updated.";
            return RedirectToAction(nameof(Index));
        }

        if (User.IsInRole("Admin"))
        {
            model.StallOptions = await GetManageableStallOptionsAsync(model.StallId);
        }
        else
        {
            model.AssignedStallName = existing.Stall.Name;
        }
        return View(model);
    }

    // POST: MENUITEMS/ToggleAvailability/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAvailability(int id, string? returnUrl = null)
    {
        var menuitem = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (menuitem == null || menuitem.Stall == null || !menuitem.Stall.IsActive)
        {
            return NotFound();
        }
        if (!User.CanManage(menuitem.Stall.OwnerId))
        {
            return Forbid();
        }

        menuitem.IsAvailable = !menuitem.IsAvailable;
        await _context.SaveChangesAsync();
        TempData["Success"] = menuitem.IsAvailable
            ? $"\"{menuitem.Name}\" is now marked Available."
            : $"\"{menuitem.Name}\" is now marked Sold Out.";

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }
        return RedirectToAction(nameof(Index));
    }

    // GET: MENUITEMS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var menuitem = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (menuitem == null || menuitem.Stall == null || !menuitem.Stall.IsActive)
        {
            return NotFound();
        }
        if (!User.CanManage(menuitem.Stall.OwnerId))
        {
            return Forbid();
        }

        return View(menuitem);
    }

    // POST: MENUITEMS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var menuitem = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (menuitem == null || menuitem.Stall == null || !menuitem.Stall.IsActive)
        {
            return NotFound();
        }
        if (!User.CanManage(menuitem.Stall.OwnerId))
        {
            return Forbid();
        }

        var hasOrders = await _context.OrderItems.AnyAsync(oi => oi.MenuItemId == menuitem.Id);
        if (hasOrders)
        {
            TempData["Error"] = $"Menu item \"{menuitem.Name}\" has existing orders and cannot be deleted. Mark it as unavailable instead.";
            return RedirectToAction(nameof(Index));
        }

        _context.MenuItems.Remove(menuitem);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Menu item \"{menuitem.Name}\" was deleted.";
        return RedirectToAction(nameof(Index));
    }

    private bool MenuItemExists(int? id)
    {
        return _context.MenuItems.Any(e => e.Id == id);
    }
}
