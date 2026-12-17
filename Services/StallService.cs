using DishFinder.Data;
using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Services;

/// <summary>
/// EF Core and Identity implementation of <see cref="IStallService"/>.
/// </summary>
public class StallService : IStallService
{
    private readonly DishFinderDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public StallService(DishFinderDbContext context, UserManager<ApplicationUser> userManager)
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

    private static bool CanManage(string? ownerId, string? userId, bool isAdmin, bool isVendor)
    {
        if (isAdmin)
        {
            return true;
        }

        return isVendor && ownerId != null && !string.IsNullOrEmpty(userId) && ownerId == userId;
    }

    public async Task<StallIndexResult> GetStallsIndexAsync(
        StallFilterRequest filter,
        string? userId,
        bool isAdmin,
        bool isVendor)
    {
        var normalizedSort = filter.SortBy?.ToLowerInvariant() switch
        {
            "top-rated" => "top-rated",
            "name" => "name",
            "stall-number" => "stall-number",
            _ => "relevance"
        };

        var normalizedStallNumber = NormalizeStallNumber(filter.StallNumber);
        var normalizedLocation = StallLocation.All.FirstOrDefault(l =>
            string.Equals(l, filter.Location?.Trim(), StringComparison.OrdinalIgnoreCase));

        var selected = (filter.SelectedCuisines ?? new List<int>())
            .Distinct()
            .ToList();

        var minPrice = filter.MinPrice;
        var maxPrice = filter.MaxPrice;

        IQueryable<Stall> query = _context.Stalls.AsNoTracking().Where(s => s.IsActive);

        var vendorHasNoStall = false;
        if (isVendor && !isAdmin)
        {
            var hasAssignedStall = !string.IsNullOrEmpty(userId)
                && await _context.Stalls.AsNoTracking().AnyAsync(s => s.IsActive && s.OwnerId == userId);
            vendorHasNoStall = !hasAssignedStall;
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

        return new StallIndexResult(viewModel, vendorHasNoStall);
    }

    public async Task<StallAccessResult> GetStallDetailsAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var stall = await _context.Stalls
            .AsNoTracking()
            .Include(s => s.MenuItems)
            .FirstOrDefaultAsync(m => m.Id == id);

        var canManage = stall != null && CanManage(stall.OwnerId, userId, isAdmin, isVendor);
        if (stall == null || (!stall.IsActive && !canManage))
        {
            return new StallAccessResult(StallAccessStatus.NotFound);
        }

        if (isVendor && !isAdmin && !canManage)
        {
            return new StallAccessResult(StallAccessStatus.Forbidden);
        }

        return new StallAccessResult(StallAccessStatus.Found, stall);
    }

    public async Task PopulateFormOptionsAsync(StallFormViewModel model, bool isAdmin)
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

        if (isAdmin)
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

    public async Task<StallMutationResult> CreateStallAsync(StallFormViewModel model, bool baseModelStateValid)
    {
        var errors = new List<StallValidationError>();

        model.StallNumber = NormalizeStallNumber(model.StallNumber);
        model.Location = string.IsNullOrWhiteSpace(model.Location) ? null : model.Location.Trim();

        if (model.Location != null && !StallLocation.All.Contains(model.Location, StringComparer.Ordinal))
        {
            errors.Add(new StallValidationError(nameof(model.Location), "Please select a valid location."));
        }

        if (model.StallNumber != null)
        {
            var duplicateNumber = await _context.Stalls
                .AsNoTracking()
                .AnyAsync(s => s.IsActive && s.StallNumber == model.StallNumber);
            if (duplicateNumber)
            {
                errors.Add(new StallValidationError(
                    nameof(model.StallNumber),
                    $"Stall number \"{model.StallNumber}\" is already in use by an active stall."));
            }
        }

        if (model.CuisineId.HasValue && !await _context.Cuisines.AnyAsync(c => c.Id == model.CuisineId.Value))
        {
            errors.Add(new StallValidationError(nameof(model.CuisineId), "Selected cuisine does not exist."));
        }

        var ownerId = string.IsNullOrWhiteSpace(model.OwnerId) ? null : model.OwnerId;
        if (ownerId != null)
        {
            var owner = await _userManager.FindByIdAsync(ownerId);
            if (owner == null || !await _userManager.IsInRoleAsync(owner, "Vendor"))
            {
                errors.Add(new StallValidationError(nameof(model.OwnerId), "Selected merchant does not exist."));
            }
        }

        if (!baseModelStateValid || errors.Count > 0)
        {
            return new StallMutationResult(StallMutationOutcome.ValidationFailed, errors);
        }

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
            return new StallMutationResult(StallMutationOutcome.Succeeded);
        }
        catch (DbUpdateException)
        {
            errors.Add(new StallValidationError(
                nameof(model.StallNumber),
                "Unable to save stall. The stall number may already be in use."));
            return new StallMutationResult(StallMutationOutcome.ValidationFailed, errors);
        }
    }

    public async Task<StallEditLoadResult> GetStallForEditAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var stall = await _context.Stalls.FindAsync(id);
        if (stall == null || !stall.IsActive)
        {
            return new StallEditLoadResult(StallAccessStatus.NotFound);
        }

        if (!CanManage(stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new StallEditLoadResult(StallAccessStatus.Forbidden);
        }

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

        await PopulateFormOptionsAsync(model, isAdmin);
        return new StallEditLoadResult(StallAccessStatus.Found, model);
    }

    public async Task<StallMutationResult> UpdateStallAsync(
        int id,
        StallFormViewModel model,
        string? userId,
        bool isAdmin,
        bool isVendor,
        bool baseModelStateValid)
    {
        var existing = await _context.Stalls.FindAsync(id);
        if (existing == null || !existing.IsActive)
        {
            return new StallMutationResult(StallMutationOutcome.NotFound);
        }

        if (!CanManage(existing.OwnerId, userId, isAdmin, isVendor))
        {
            return new StallMutationResult(StallMutationOutcome.Forbidden);
        }

        var errors = new List<StallValidationError>();

        if (model.CuisineId.HasValue && !await _context.Cuisines.AnyAsync(c => c.Id == model.CuisineId.Value))
        {
            errors.Add(new StallValidationError(nameof(model.CuisineId), "Selected cuisine does not exist."));
        }

        if (isAdmin)
        {
            model.StallNumber = NormalizeStallNumber(model.StallNumber);
            model.Location = string.IsNullOrWhiteSpace(model.Location) ? null : model.Location.Trim();

            if (model.Location != null && !StallLocation.All.Contains(model.Location, StringComparer.Ordinal))
            {
                errors.Add(new StallValidationError(nameof(model.Location), "Please select a valid location."));
            }

            if (model.StallNumber != null)
            {
                var duplicateNumber = await _context.Stalls
                    .AsNoTracking()
                    .AnyAsync(s => s.IsActive && s.Id != existing.Id && s.StallNumber == model.StallNumber);
                if (duplicateNumber)
                {
                    errors.Add(new StallValidationError(
                        nameof(model.StallNumber),
                        $"Stall number \"{model.StallNumber}\" is already in use by an active stall."));
                }
            }

            if (!string.IsNullOrWhiteSpace(model.OwnerId))
            {
                var owner = await _userManager.FindByIdAsync(model.OwnerId);
                if (owner == null || !await _userManager.IsInRoleAsync(owner, "Vendor"))
                {
                    errors.Add(new StallValidationError(nameof(model.OwnerId), "Selected merchant does not exist."));
                }
            }
        }
        else
        {
            // Vendors cannot modify admin-managed stall fields
            model.StallNumber = existing.StallNumber;
            model.Location = existing.Location;
            model.OwnerId = existing.OwnerId;
        }

        if (!baseModelStateValid || errors.Count > 0)
        {
            return new StallMutationResult(StallMutationOutcome.ValidationFailed, errors);
        }

        existing.Name = model.Name;
        existing.Description = model.Description;
        existing.CuisineId = model.CuisineId;
        if (isAdmin)
        {
            existing.StallNumber = model.StallNumber;
            existing.Location = model.Location;
            existing.OwnerId = string.IsNullOrWhiteSpace(model.OwnerId) ? null : model.OwnerId;
        }

        try
        {
            await _context.SaveChangesAsync();
            return new StallMutationResult(StallMutationOutcome.Succeeded);
        }
        catch (DbUpdateException)
        {
            errors.Add(new StallValidationError(
                nameof(model.StallNumber),
                "Unable to save stall. The stall number may already be in use."));
            return new StallMutationResult(StallMutationOutcome.ValidationFailed, errors);
        }
    }

    public async Task<StallAccessResult> GetStallForDeleteAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var stall = await _context.Stalls
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id);

        if (stall == null || !stall.IsActive)
        {
            return new StallAccessResult(StallAccessStatus.NotFound);
        }

        if (!CanManage(stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new StallAccessResult(StallAccessStatus.Forbidden);
        }

        return new StallAccessResult(StallAccessStatus.Found, stall);
    }

    public async Task<StallDeleteResult> DeleteStallAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var stall = await _context.Stalls
            .Include(s => s.MenuItems)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (stall == null || !stall.IsActive)
        {
            return new StallDeleteResult(StallDeleteOutcome.NotFound);
        }

        if (!CanManage(stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new StallDeleteResult(StallDeleteOutcome.Forbidden);
        }

        var menuItemIds = stall.MenuItems.Select(m => m.Id).ToList();
        var hasOrders = await _context.Orders.AnyAsync(o => o.StallId == stall.Id)
            || (menuItemIds.Count > 0 && await _context.OrderItems.AnyAsync(oi => oi.MenuItemId.HasValue && menuItemIds.Contains(oi.MenuItemId.Value)));

        string message;
        if (hasOrders)
        {
            // Soft-delete stalls with order history so past orders remain intact
            stall.IsActive = false;
            foreach (var item in stall.MenuItems)
            {
                item.IsAvailable = false;
            }
            message = $"Stall \"{stall.Name}\" has existing orders and was deactivated so order history is preserved.";
        }
        else
        {
            if (stall.MenuItems.Count > 0)
            {
                _context.MenuItems.RemoveRange(stall.MenuItems);
            }
            _context.Stalls.Remove(stall);
            message = $"Stall \"{stall.Name}\" was deleted.";
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new StallDeleteResult(
                StallDeleteOutcome.Failed,
                $"Stall \"{stall.Name}\" was modified or already removed. Please refresh and try again.");
        }
        catch (DbUpdateException)
        {
            return new StallDeleteResult(
                StallDeleteOutcome.Failed,
                $"Unable to delete stall \"{stall.Name}\" because it may now have linked orders. Please refresh and try again.");
        }
        return new StallDeleteResult(StallDeleteOutcome.Succeeded, message);
    }
}
