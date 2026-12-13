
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
    // GET: MENUITEMS
    [AllowAnonymous]
    public async Task<IActionResult> Index(string? searchQuery)
    {
        // 1. Start the query
        var query = _context.MenuItems
            .Include(m => m.Stall)
            .Where(m => m.Stall != null && m.Stall.IsActive);

        // 2. Apply the search filter if they typed something
        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var term = searchQuery.Trim();
            query = query.Where(m =>
                m.Name.Contains(term) ||
                (m.Description != null && m.Description.Contains(term)) ||
                (m.Stall != null && m.Stall.Name.Contains(term)) // Also search by Stall name
            );
        }

        // 3. Execute query
        var menuItems = await query.ToListAsync();

        // 4. Pass the search term to the view so it doesn't disappear from the search box
        ViewData["CurrentFilter"] = searchQuery;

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

        return View(menuitem);
    }

    // GET: MENUITEMS/Create
    public async Task<IActionResult> Create()
    {
        var stallOptions = await GetManageableStallOptionsAsync();

        if (!stallOptions.Any())
        {
            TempData["Error"] = "You need to create a stall before adding menu items.";
            return RedirectToAction("Create", "Stalls");
        }

        return View(new MenuItemFormViewModel { StallOptions = stallOptions });
    }

    // POST: MENUITEMS/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MenuItemFormViewModel model)
    {
        if (model.StallId.HasValue)
        {
            var stall = await _context.Stalls.FindAsync(model.StallId.Value);
            if (stall == null || !stall.IsActive || !User.CanManage(stall.OwnerId))
            {
                return Forbid();
            }
        }

        if (ModelState.IsValid)
        {
            var menuitem = new MenuItem
            {
                Name = model.Name,
                Price = model.Price,
                Description = model.Description,
                IsAvailable = model.IsAvailable,
                StallId = model.StallId,
                Stock = model.Stock
            };

            if (model.ImageFile != null && model.ImageFile.Length > 0)
            {
                // 1. Generate a unique filename
                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(model.ImageFile.FileName);
                var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "menuitems", fileName);

                // 2. Save the file to wwwroot/images/menuitems
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.ImageFile.CopyToAsync(stream);
                }

                // 3. Save the relative path to the database
                menuitem.ImageUrl = "/images/menuitems/" + fileName;
            }
            _context.Add(menuitem);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        model.StallOptions = await GetManageableStallOptionsAsync(model.StallId);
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
        if (menuitem == null)
        {
            return NotFound();
        }
        if (!User.CanManage(menuitem.Stall?.OwnerId))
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
            Stock = menuitem.Stock,
            StallOptions = await GetManageableStallOptionsAsync(menuitem.StallId)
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
        if (existing == null)
        {
            return NotFound();
        }
        if (!User.CanManage(existing.Stall?.OwnerId))
        {
            return Forbid();
        }

        if (model.StallId.HasValue)
        {
            var targetStall = await _context.Stalls.FindAsync(model.StallId.Value);
            if (targetStall == null || !targetStall.IsActive || !User.CanManage(targetStall.OwnerId)) return Forbid();
        }

        if (ModelState.IsValid)
        {
            existing.Name = model.Name;
            existing.Price = model.Price;
            existing.Description = model.Description;
            existing.IsAvailable = model.IsAvailable;
            existing.StallId = model.StallId;
            existing.Stock = model.Stock;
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
                var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "menuitems");
                Directory.CreateDirectory(folderPath); // Safety net

                var filePath = Path.Combine(folderPath, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.ImageFile.CopyToAsync(stream);
                }

                // 3. Update the database path
                existing.ImageUrl = "/images/menuitems/" + fileName;
            }
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        model.StallOptions = await GetManageableStallOptionsAsync(model.StallId);
        return View(model);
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
        if (menuitem == null)
        {
            return NotFound();
        }
        if (!User.CanManage(menuitem.Stall?.OwnerId))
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

        if (menuitem == null)
        {
            return NotFound();
        }
        if (!User.CanManage(menuitem.Stall?.OwnerId))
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
