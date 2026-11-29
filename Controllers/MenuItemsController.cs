
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DishFinder.Models;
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
        // TODO: if the user is an Admin, return all stalls (_context.Stalls)
        if (User.IsInRole("Admin")) return _context.Stalls;
        // TODO: otherwise only stalls where OwnerId equals the current user's id
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return _context.Stalls.Where(s => s.OwnerId == userId);
    }

    // GET: MENUITEMS
    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        var menuItems = await _context.MenuItems
            .Include(m => m.Stall)
            .ToListAsync();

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
        if (menuitem == null)
        {
            return NotFound();
        }

        return View(menuitem);
    }

    // GET: MENUITEMS/Create
    public async Task<IActionResult> Create()
    {
        var stalls = await GetManageableStalls().ToListAsync();

        if (!stalls.Any())
        {
            TempData["Message"] = "You need to create a stall before adding foods.";
            return RedirectToAction("Create", "Stalls");
        }
        ViewData["StallId"] = new SelectList(GetManageableStalls(), "Id", "Name");
        
        return View();
    }

    // POST: MENUITEMS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Id,Name,Price,Description,IsAvailable,StallId")] MenuItem menuitem)
    {
        // TODO: load the stall with Id == menuItem.StallId.
        //       If it doesn't exist, or !User.CanManage(thatStall.OwnerId), return Forbid()
        //       (catches a tampered dropdown value)
        var stall = await _context.Stalls.FindAsync(menuitem.StallId);
        if (stall == null || !User.CanManage(stall.OwnerId))
        {
            return Forbid();
        }
        if (ModelState.IsValid)
        {
            _context.Add(menuitem);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        ViewData["StallId"] = new SelectList(GetManageableStalls(),"Id", "Name", menuitem.StallId);
        return View(menuitem);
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
        if (!User.CanManage(menuitem.Stall?.OwnerId))
        {
            return Forbid();
        }
        ViewData["StallId"] = new SelectList(GetManageableStalls(), "Id", "Name", menuitem.StallId);
        if (menuitem == null)
        {
            return NotFound();
        }
        return View(menuitem);
    }

    // POST: MENUITEMS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, [Bind("Id,Name,Price,Description,IsAvailable,StallId")] MenuItem menuitem)
    {
        if (id != menuitem.Id)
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
        var targetStall = await _context.Stalls.FindAsync(menuitem.StallId);
        if (targetStall == null || !User.CanManage(targetStall.OwnerId)) return Forbid();

        if (ModelState.IsValid)
        {
            // TODO: copy Name, Description, Price, IsAvailable, StallId from `posted` onto `existing`
            // TODO: save and redirect
            existing.Name = menuitem.Name;
            existing.Price = menuitem.Price;
            existing.Description = menuitem.Description;
            existing.IsAvailable = menuitem.IsAvailable;
            existing.StallId = menuitem.StallId;
            /*Obsolete code from before user validation.
             * try
            {
                _context.Update(menuitem);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!MenuItemExists(menuitem.Id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }*/
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        ViewData["StallId"] = new SelectList(GetManageableStalls(), "Id", "Name", menuitem.StallId);
        return View(menuitem);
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

        _context.MenuItems.Remove(menuitem);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool MenuItemExists(int? id)
    {
        return _context.MenuItems.Any(e => e.Id == id);
    }
}
