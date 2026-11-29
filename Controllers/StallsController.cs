
using DishFinder.Extensions;
using DishFinder.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

[Authorize(Roles = "Admin,Vendor")]
public class StallsController : Controller
{
    private readonly DishFinderDbContext _context;

    public StallsController(DishFinderDbContext context)
    {
        _context = context;
    }

    [AllowAnonymous]
    // GET: STALLS
    public async Task<IActionResult> Index()    
    {
        return View(await _context.Stalls.ToListAsync());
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
        if (stall == null)
        {
            return NotFound();
        }

        return View(stall);
    }

    // GET: STALLS/Create
    public IActionResult Create()
    {
        return View();
    }

    // POST: STALLS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Id,Name,Description,Location,MenuItems")] Stall stall)
    {
        stall.OwnerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (ModelState.IsValid)
        {
            _context.Add(stall);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        return View(stall);
    }

    // GET: STALLS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var stall = await _context.Stalls.FindAsync(id);
        if (stall == null) return NotFound();
        if (!User.CanManage(stall.OwnerId)) return Forbid();//forbid if user is not the stall owner.
        return View(stall);
    }

    // POST: STALLS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, [Bind("Id,Name,Description,Location,MenuItems")] Stall stall)
    {
        /* This is how the code looked like before ownership validation.
         *if (id != stall.Id)
        {
            return NotFound();
        }
        if (!User.CanManage(stall.OwnerId))
        {
            return Forbid();
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(stall);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!StallExists(stall.Id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            return RedirectToAction(nameof(Index));
        }
        return View(stall);*/
        if (id != stall.Id) return NotFound();

        var existing = await _context.Stalls.FindAsync(id);
        if (existing == null) return NotFound();
        // owner check -> Forbid()
        if (!User.CanManage(existing.OwnerId)) return Forbid();

        if (ModelState.IsValid)
        {
            // TODO: copy Name, Description, Location from `stall` onto `existing`
            existing.Name = stall.Name;
            existing.Description = stall.Description; 
            existing.Location = stall.Location;
            // TODO: await _context.SaveChangesAsync(); then redirect to Index
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        return View(stall);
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
        if (stall == null)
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
        var stall = await _context.Stalls.FindAsync(id);
        if(stall == null)
        {
            return NotFound();
        }
        if (!User.CanManage(stall.OwnerId))
        {
            return Forbid();
        }
        if (stall != null)
        {
            _context.Stalls.Remove(stall);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }


    private bool StallExists(int? id)
    {
        return _context.Stalls.Any(e => e.Id == id);
    }
}
