using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Services;

/// <summary>
/// EF Core implementation of <see cref="IMenuItemService"/>.
/// </summary>
public class MenuItemService : IMenuItemService
{
    private readonly DishFinderDbContext _context;

    public MenuItemService(DishFinderDbContext context)
    {
        _context = context;
    }

    private static bool CanManage(string? ownerId, string? userId, bool isAdmin, bool isVendor)
    {
        if (isAdmin)
        {
            return true;
        }

        return isVendor && ownerId != null && !string.IsNullOrEmpty(userId) && ownerId == userId;
    }

    private IQueryable<Stall> GetManageableStalls(string? userId, bool isAdmin)
    {
        if (isAdmin)
        {
            return _context.Stalls.Where(s => s.IsActive);
        }

        return _context.Stalls.Where(s => s.IsActive && s.OwnerId == userId);
    }

    private async Task<List<SelectListItem>> GetManageableStallOptionsAsync(
        string? userId,
        bool isAdmin,
        int? selectedStallId = null)
    {
        var stalls = await GetManageableStalls(userId, isAdmin)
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

    public async Task<MenuItemIndexResult> GetMenuItemsIndexAsync(string? userId, bool isAdmin, bool isVendor)
    {
        IQueryable<MenuItem> query = _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Stall)
            .Where(m => m.Stall != null && m.Stall.IsActive);

        var vendorHasNoStall = false;
        if (isVendor && !isAdmin)
        {
            var hasAssignedStall = !string.IsNullOrEmpty(userId)
                && await _context.Stalls.AsNoTracking().AnyAsync(s => s.IsActive && s.OwnerId == userId);
            vendorHasNoStall = !hasAssignedStall;
            query = query.Where(m => m.Stall!.OwnerId == userId);
        }

        var items = await query.ToListAsync();
        return new MenuItemIndexResult(items, vendorHasNoStall);
    }

    public async Task<MenuItemAccessResult> GetMenuItemDetailsAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var menuItem = await _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);

        var canManage = menuItem?.Stall != null && CanManage(menuItem.Stall.OwnerId, userId, isAdmin, isVendor);
        if (menuItem == null || (menuItem.Stall != null && !menuItem.Stall.IsActive && !canManage))
        {
            return new MenuItemAccessResult(MenuItemAccessStatus.NotFound);
        }

        if (isVendor && !isAdmin && !canManage)
        {
            return new MenuItemAccessResult(MenuItemAccessStatus.Forbidden);
        }

        return new MenuItemAccessResult(MenuItemAccessStatus.Found, menuItem);
    }

    public async Task<MenuItemCreateLoadResult> GetCreateFormAsync(string? userId, bool isAdmin)
    {
        if (isAdmin)
        {
            var stallOptions = await GetManageableStallOptionsAsync(userId, isAdmin: true);
            if (!stallOptions.Any())
            {
                return new MenuItemCreateLoadResult(
                    MenuItemCreateLoadStatus.NoStallsForAdmin,
                    ErrorMessage: "You need to create a stall before adding menu items.");
            }

            return new MenuItemCreateLoadResult(
                MenuItemCreateLoadStatus.Ready,
                new MenuItemFormViewModel { StallOptions = stallOptions });
        }

        var assignedStall = await _context.Stalls
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.IsActive && s.OwnerId == userId);

        if (assignedStall == null)
        {
            return new MenuItemCreateLoadResult(
                MenuItemCreateLoadStatus.VendorHasNoStall,
                ErrorMessage: "No stall assigned yet, please wait to be assigned.");
        }

        return new MenuItemCreateLoadResult(
            MenuItemCreateLoadStatus.Ready,
            new MenuItemFormViewModel
            {
                StallId = assignedStall.Id,
                AssignedStallName = assignedStall.Name
            });
    }

    public async Task<MenuItemMutationResult> CreateMenuItemAsync(
        MenuItemFormViewModel model,
        string? userId,
        bool isAdmin,
        bool isVendor,
        bool baseModelStateValid)
    {
        int? resolvedStallId;
        string? assignedStallName = null;

        if (isAdmin)
        {
            if (model.StallId.HasValue)
            {
                var stall = await _context.Stalls.FindAsync(model.StallId.Value);
                if (stall == null || !stall.IsActive || !CanManage(stall.OwnerId, userId, isAdmin, isVendor))
                {
                    return new MenuItemMutationResult(MenuItemMutationOutcome.Forbidden);
                }
            }
            resolvedStallId = model.StallId;
        }
        else
        {
            var assignedStall = await _context.Stalls
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.IsActive && s.OwnerId == userId);

            if (assignedStall == null)
            {
                return new MenuItemMutationResult(
                    MenuItemMutationOutcome.VendorHasNoStall,
                    "No stall assigned yet, please wait to be assigned.");
            }

            // Never trust StallId from the form for Vendors
            resolvedStallId = assignedStall.Id;
            assignedStallName = assignedStall.Name;
        }

        if (baseModelStateValid)
        {
            var menuItem = new MenuItem
            {
                Name = model.Name,
                Price = model.Price,
                Description = model.Description,
                IsAvailable = model.IsAvailable,
                StallId = resolvedStallId
            };
            _context.Add(menuItem);
            try
            {
                await _context.SaveChangesAsync();
                return new MenuItemMutationResult(
                    MenuItemMutationOutcome.Succeeded,
                    $"Menu item \"{menuItem.Name}\" was created.");
            }
            catch (DbUpdateException)
            {
                if (isAdmin)
                {
                    model.StallOptions = await GetManageableStallOptionsAsync(userId, isAdmin: true, model.StallId);
                }
                else
                {
                    model.AssignedStallName = assignedStallName;
                }
                return new MenuItemMutationResult(
                    MenuItemMutationOutcome.Failed,
                    "Unable to save the menu item. Please verify the selected stall and try again.");
            }
        }

        if (isAdmin)
        {
            model.StallOptions = await GetManageableStallOptionsAsync(userId, isAdmin: true, model.StallId);
        }
        else
        {
            model.AssignedStallName = assignedStallName;
        }

        return new MenuItemMutationResult(MenuItemMutationOutcome.ValidationFailed);
    }

    public async Task<MenuItemEditLoadResult> GetEditFormAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var menuItem = await _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (menuItem == null || menuItem.Stall == null || !menuItem.Stall.IsActive)
        {
            return new MenuItemEditLoadResult(MenuItemAccessStatus.NotFound);
        }

        if (!CanManage(menuItem.Stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new MenuItemEditLoadResult(MenuItemAccessStatus.Forbidden);
        }

        var model = new MenuItemFormViewModel
        {
            Id = menuItem.Id,
            Name = menuItem.Name,
            Price = menuItem.Price,
            Description = menuItem.Description,
            IsAvailable = menuItem.IsAvailable,
            StallId = menuItem.StallId,
            AssignedStallName = menuItem.Stall.Name,
            StallOptions = isAdmin
                ? await GetManageableStallOptionsAsync(userId, isAdmin: true, menuItem.StallId)
                : Enumerable.Empty<SelectListItem>()
        };

        return new MenuItemEditLoadResult(MenuItemAccessStatus.Found, model);
    }

    public async Task<MenuItemMutationResult> UpdateMenuItemAsync(
        int id,
        MenuItemFormViewModel model,
        string? userId,
        bool isAdmin,
        bool isVendor,
        bool baseModelStateValid)
    {
        var existing = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (existing == null || existing.Stall == null || !existing.Stall.IsActive)
        {
            return new MenuItemMutationResult(MenuItemMutationOutcome.NotFound);
        }

        if (!CanManage(existing.Stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new MenuItemMutationResult(MenuItemMutationOutcome.Forbidden);
        }

        if (isAdmin)
        {
            if (model.StallId.HasValue)
            {
                var targetStall = await _context.Stalls.FindAsync(model.StallId.Value);
                if (targetStall == null || !targetStall.IsActive || !CanManage(targetStall.OwnerId, userId, isAdmin, isVendor))
                {
                    return new MenuItemMutationResult(MenuItemMutationOutcome.Forbidden);
                }
            }
        }
        else
        {
            // Never allow Vendors to reassign StallId from the form
            model.StallId = existing.StallId;
        }

        if (baseModelStateValid)
        {
            existing.Name = model.Name;
            existing.Price = model.Price;
            existing.Description = model.Description;
            existing.IsAvailable = model.IsAvailable;
            if (isAdmin)
            {
                existing.StallId = model.StallId;
            }
            try
            {
                await _context.SaveChangesAsync();
                return new MenuItemMutationResult(
                    MenuItemMutationOutcome.Succeeded,
                    $"Menu item \"{existing.Name}\" was updated.");
            }
            catch (DbUpdateException ex)
            {
                if (isAdmin)
                {
                    model.StallOptions = await GetManageableStallOptionsAsync(userId, isAdmin: true, model.StallId);
                }
                else
                {
                    model.AssignedStallName = existing.Stall.Name;
                }
                var errorMessage = ex is DbUpdateConcurrencyException
                    ? "Unable to save changes because this menu item was modified or removed. Please refresh and try again."
                    : "Unable to save changes to this menu item. Please try again.";
                return new MenuItemMutationResult(MenuItemMutationOutcome.Failed, errorMessage);
            }
        }

        if (isAdmin)
        {
            model.StallOptions = await GetManageableStallOptionsAsync(userId, isAdmin: true, model.StallId);
        }
        else
        {
            model.AssignedStallName = existing.Stall.Name;
        }

        return new MenuItemMutationResult(MenuItemMutationOutcome.ValidationFailed);
    }

    public async Task<MenuItemMutationResult> ToggleAvailabilityAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var menuItem = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (menuItem == null || menuItem.Stall == null || !menuItem.Stall.IsActive)
        {
            return new MenuItemMutationResult(MenuItemMutationOutcome.NotFound);
        }

        if (!CanManage(menuItem.Stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new MenuItemMutationResult(MenuItemMutationOutcome.Forbidden);
        }

        menuItem.IsAvailable = !menuItem.IsAvailable;
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new MenuItemMutationResult(
                MenuItemMutationOutcome.Failed,
                $"\"{menuItem.Name}\" was modified or removed. Please refresh and try again.");
        }
        catch (DbUpdateException)
        {
            return new MenuItemMutationResult(
                MenuItemMutationOutcome.Failed,
                $"Unable to update availability for \"{menuItem.Name}\". Please try again.");
        }

        var message = menuItem.IsAvailable
            ? $"\"{menuItem.Name}\" is now marked Available."
            : $"\"{menuItem.Name}\" is now marked Sold Out.";

        return new MenuItemMutationResult(MenuItemMutationOutcome.Succeeded, message);
    }

    public async Task<MenuItemAccessResult> GetMenuItemForDeleteAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var menuItem = await _context.MenuItems
            .AsNoTracking()
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (menuItem == null || menuItem.Stall == null || !menuItem.Stall.IsActive)
        {
            return new MenuItemAccessResult(MenuItemAccessStatus.NotFound);
        }

        if (!CanManage(menuItem.Stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new MenuItemAccessResult(MenuItemAccessStatus.Forbidden);
        }

        return new MenuItemAccessResult(MenuItemAccessStatus.Found, menuItem);
    }

    public async Task<MenuItemDeleteResult> DeleteMenuItemAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var menuItem = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (menuItem == null || menuItem.Stall == null || !menuItem.Stall.IsActive)
        {
            return new MenuItemDeleteResult(MenuItemDeleteOutcome.NotFound);
        }

        if (!CanManage(menuItem.Stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new MenuItemDeleteResult(MenuItemDeleteOutcome.Forbidden);
        }

        var hasOrders = await _context.OrderItems.AnyAsync(oi => oi.MenuItemId == menuItem.Id);
        if (hasOrders)
        {
            return new MenuItemDeleteResult(
                MenuItemDeleteOutcome.HasExistingOrders,
                $"Menu item \"{menuItem.Name}\" has existing orders and cannot be deleted. Mark it as unavailable instead.");
        }

        _context.MenuItems.Remove(menuItem);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new MenuItemDeleteResult(
                MenuItemDeleteOutcome.Failed,
                $"Menu item \"{menuItem.Name}\" was modified or already removed. Please refresh and try again.");
        }
        catch (DbUpdateException)
        {
            return new MenuItemDeleteResult(
                MenuItemDeleteOutcome.Failed,
                $"Unable to delete menu item \"{menuItem.Name}\" because it may now be referenced by an order. Please refresh and try again.");
        }

        return new MenuItemDeleteResult(
            MenuItemDeleteOutcome.Succeeded,
            $"Menu item \"{menuItem.Name}\" was deleted.");
    }
}
