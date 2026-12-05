
using DishFinder.Extensions;
using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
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

    private async Task SetCuisineOptionsAsync(int? selectedCuisineId = null)
    {
        var cuisines = await _context.Cuisines
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .ToListAsync();
        ViewBag.CuisineOptions = new SelectList(cuisines, "Id", "Name", selectedCuisineId);
    }

    [AllowAnonymous]
    // GET: STALLS
    public async Task<IActionResult> Index(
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

        IQueryable<Stall> query = _context.Stalls.AsNoTracking();

        if (selected.Count > 0)
        {
            query = query.Where(s => s.CuisineId.HasValue && selected.Contains(s.CuisineId.Value));
        }

        if (minPrice.HasValue || maxPrice.HasValue)
        {
            query = query.Where(s => s.MenuItems.Any(m =>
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
        if (stall == null)
        {
            return NotFound();
        }

        return View(stall);
    }

    // GET: STALLS/Create
    public async Task<IActionResult> Create()
    {
        await SetCuisineOptionsAsync();
        return View();
    }

    // POST: STALLS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Id,Name,Description,Location,CuisineId")] Stall stall)
    {
        stall.OwnerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (ModelState.IsValid)
        {
            _context.Add(stall);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        await SetCuisineOptionsAsync(stall.CuisineId);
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
        await SetCuisineOptionsAsync(stall.CuisineId);
        return View(stall);
    }

    // POST: STALLS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, [Bind("Id,Name,Description,Location,CuisineId")] Stall stall)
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
            //copy Name, Description, Location, CuisineId from `stall` onto `existing`
            existing.Name = stall.Name;
            existing.Description = stall.Description; 
            existing.Location = stall.Location;
            existing.CuisineId = stall.CuisineId;
            //await _context.SaveChangesAsync(); then redirect to Index
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        await SetCuisineOptionsAsync(stall.CuisineId);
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
