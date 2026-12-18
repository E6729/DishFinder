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
    private const long MaxImageBytes = 2 * 1024 * 1024;
    private const string MenuItemImagesPrefix = "/images/menuitems/";
    private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    private readonly DishFinderDbContext _context;
    private readonly IWebHostEnvironment _environment;

    public MenuItemService(DishFinderDbContext context, IWebHostEnvironment environment)
    {
        _context = context;
        _environment = environment;
    }

    private static string? ValidateImageFile(IFormFile? file)
    {
        if (file == null)
        {
            return null;
        }

        if (file.Length == 0)
        {
            return "The uploaded image file is empty.";
        }

        if (file.Length > MaxImageBytes)
        {
            return "Menu item image must be 2 MB or smaller.";
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(extension, StringComparer.Ordinal))
        {
            return "Only JPG, PNG, and WEBP images are allowed.";
        }

        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return "Please upload a valid image file.";
        }

        return null;
    }

    private async Task<string> SaveImageFileAsync(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var folderPath = Path.Combine(_environment.WebRootPath, "images", "menuitems");
        Directory.CreateDirectory(folderPath);

        var fullPath = Path.Combine(folderPath, fileName);
        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return MenuItemImagesPrefix + fileName;
    }

    private void DeleteImageFile(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)
            || !imageUrl.StartsWith(MenuItemImagesPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Use only the file name so a stored path can never escape wwwroot/images/menuitems
        var fileName = Path.GetFileName(imageUrl);
        if (string.IsNullOrWhiteSpace(fileName) || fileName == ".gitkeep")
        {
            return;
        }

        var fullPath = Path.Combine(_environment.WebRootPath, "images", "menuitems", fileName);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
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

    public async Task<MenuItemIndexResult> GetMenuItemsIndexAsync(
        MenuItemFilterRequest filter,
        string? userId,
        bool isAdmin,
        bool isVendor)
    {
        var normalizedSort = filter.SortBy?.ToLowerInvariant() switch
        {
            "top-rated" => "top-rated",
            "most-reviewed" => "most-reviewed",
            "name" => "name",
            "name-desc" => "name-desc",
            _ => "relevance"
        };

        var normalizedPriceSort = filter.PriceSort?.ToLowerInvariant() switch
        {
            "asc" => "asc",
            "desc" => "desc",
            _ => ""
        };

        var normalizedAvailability = filter.Availability?.ToLowerInvariant() switch
        {
            "available" => "available",
            "sold-out" => "sold-out",
            _ => "all"
        };

        var trimmedSearch = string.IsNullOrWhiteSpace(filter.SearchQuery)
            ? null
            : filter.SearchQuery.Trim();
        var normalizedLocation = StallLocation.All.FirstOrDefault(l =>
            string.Equals(l, filter.Location?.Trim(), StringComparison.OrdinalIgnoreCase));

        var minPrice = filter.MinPrice;
        var maxPrice = filter.MaxPrice;
        if (minPrice.HasValue && minPrice.Value < 0) minPrice = 0;
        if (maxPrice.HasValue && maxPrice.Value < 0) maxPrice = 0;
        if (minPrice.HasValue && maxPrice.HasValue && minPrice.Value > maxPrice.Value)
        {
            (minPrice, maxPrice) = (maxPrice, minPrice);
        }

        IQueryable<MenuItem> query = _context.MenuItems
            .AsNoTracking()
            .Where(m => m.Stall != null && m.Stall.IsActive);

        // Merchants can browse all active menu items to order from other stalls;
        // edit/toggle/delete actions stay restricted to their own stall via CanManage.
        var vendorHasNoStall = false;

        if (normalizedAvailability == "available")
        {
            query = query.Where(m => m.IsAvailable);
        }
        else if (normalizedAvailability == "sold-out")
        {
            query = query.Where(m => !m.IsAvailable);
        }

        if (trimmedSearch != null)
        {
            var termUpper = trimmedSearch.ToUpperInvariant();
            var stallNumberTerm = termUpper.StartsWith("STALL ", StringComparison.Ordinal)
                ? termUpper["STALL ".Length..].Trim()
                : termUpper;

            query = query.Where(m =>
                m.Name.ToUpper().Contains(termUpper)
                || (m.Description != null && m.Description.ToUpper().Contains(termUpper))
                || (m.Stall != null && m.Stall.Name.ToUpper().Contains(termUpper))
                || (m.Stall != null && m.Stall.StallNumber != null && !string.IsNullOrEmpty(stallNumberTerm)
                    && m.Stall.StallNumber.ToUpper().Contains(stallNumberTerm)));
        }

        if (normalizedLocation != null)
        {
            query = query.Where(m => m.Stall != null && m.Stall.Location == normalizedLocation);
        }

        if (minPrice.HasValue)
        {
            query = query.Where(m => m.Price >= minPrice.Value);
        }

        if (maxPrice.HasValue)
        {
            query = query.Where(m => m.Price <= maxPrice.Value);
        }

        var projected = query.Select(m => new
        {
            Item = new MenuItemListItemViewModel
            {
                Id = m.Id,
                Name = m.Name,
                Price = m.Price,
                Description = m.Description,
                IsAvailable = m.IsAvailable,
                ImageUrl = m.ImageUrl,
                StallId = m.StallId,
                StallName = m.Stall != null ? m.Stall.Name : null,
                StallNumber = m.Stall != null ? m.Stall.StallNumber : null,
                StallOwnerId = m.Stall != null ? m.Stall.OwnerId : null,
                StallLocation = m.Stall != null ? m.Stall.Location : null
            },
            StallAverageRating = m.Stall != null ? m.Stall.Reviews.Average(r => (double?)r.Rating) : null,
            StallReviewCount = m.Stall != null ? m.Stall.Reviews.Count() : 0
        });

        if (normalizedSort is "top-rated" or "most-reviewed")
        {
            projected = projected.Where(x => x.StallReviewCount > 0);
        }

        var searchLower = trimmedSearch?.ToLowerInvariant();
        var ordered = normalizedSort switch
        {
            "top-rated" => projected
                .OrderBy(x => x.StallAverageRating == null ? 1 : 0)
                .ThenByDescending(x => x.StallAverageRating)
                .ThenByDescending(x => x.StallReviewCount),
            "most-reviewed" => projected
                .OrderByDescending(x => x.StallReviewCount)
                .ThenBy(x => x.StallAverageRating == null ? 1 : 0)
                .ThenByDescending(x => x.StallAverageRating),
            "name" => projected.OrderBy(x => x.Item.Name),
            "name-desc" => projected.OrderByDescending(x => x.Item.Name),
            _ when !string.IsNullOrEmpty(searchLower) => projected
                .OrderBy(x => x.Item.Name.ToLower() == searchLower ? 0
                    : x.Item.Name.ToLower().StartsWith(searchLower) ? 1
                    : x.Item.Name.ToLower().Contains(searchLower) ? 2 : 3),
            _ when normalizedPriceSort == "asc" => projected.OrderBy(x => x.Item.Price),
            _ when normalizedPriceSort == "desc" => projected.OrderByDescending(x => x.Item.Price),
            _ => projected.OrderByDescending(x => x.Item.IsAvailable)
        };

        var applyPriceAsTieBreaker = normalizedSort != "relevance" || !string.IsNullOrEmpty(searchLower);
        if (applyPriceAsTieBreaker && normalizedPriceSort == "asc")
        {
            ordered = ordered.ThenBy(x => x.Item.Price);
        }
        else if (applyPriceAsTieBreaker && normalizedPriceSort == "desc")
        {
            ordered = ordered.ThenByDescending(x => x.Item.Price);
        }

        var items = await ordered
            .ThenBy(x => x.Item.Name)
            .ThenBy(x => x.Item.Id)
            .Select(x => x.Item)
            .ToListAsync();

        var viewModel = new MenuItemIndexViewModel
        {
            SearchQuery = trimmedSearch,
            SortBy = normalizedSort,
            PriceSort = normalizedPriceSort,
            Availability = normalizedAvailability,
            SelectedLocation = normalizedLocation,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            AvailableLocations = StallLocation.All,
            Items = items
        };

        return new MenuItemIndexResult(viewModel, vendorHasNoStall);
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

        var imageError = ValidateImageFile(model.ImageFile);
        if (baseModelStateValid && imageError == null)
        {
            var savedImageUrl = model.ImageFile != null
                ? await SaveImageFileAsync(model.ImageFile)
                : null;

            var menuItem = new MenuItem
            {
                Name = model.Name,
                Price = model.Price,
                Description = model.Description,
                IsAvailable = model.IsAvailable,
                ImageUrl = savedImageUrl,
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
                DeleteImageFile(savedImageUrl);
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

        return imageError != null
            ? new MenuItemMutationResult(MenuItemMutationOutcome.ValidationFailed, imageError, nameof(model.ImageFile))
            : new MenuItemMutationResult(MenuItemMutationOutcome.ValidationFailed);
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
            ImageUrl = menuItem.ImageUrl,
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

        var imageError = ValidateImageFile(model.ImageFile);
        if (baseModelStateValid && imageError == null)
        {
            var oldImageUrl = existing.ImageUrl;
            string? newImageUrl = null;
            if (model.ImageFile != null)
            {
                newImageUrl = await SaveImageFileAsync(model.ImageFile);
                existing.ImageUrl = newImageUrl;
            }
            else if (model.RemoveImage)
            {
                existing.ImageUrl = null;
            }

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
                if (newImageUrl != null || model.RemoveImage)
                {
                    DeleteImageFile(oldImageUrl);
                }
                return new MenuItemMutationResult(
                    MenuItemMutationOutcome.Succeeded,
                    $"Menu item \"{existing.Name}\" was updated.");
            }
            catch (DbUpdateException ex)
            {
                DeleteImageFile(newImageUrl);
                model.ImageUrl = oldImageUrl;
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

        // Keep the existing preview visible when returning validation errors
        model.ImageUrl = existing.ImageUrl;
        if (isAdmin)
        {
            model.StallOptions = await GetManageableStallOptionsAsync(userId, isAdmin: true, model.StallId);
        }
        else
        {
            model.AssignedStallName = existing.Stall.Name;
        }

        return imageError != null
            ? new MenuItemMutationResult(MenuItemMutationOutcome.ValidationFailed, imageError, nameof(model.ImageFile))
            : new MenuItemMutationResult(MenuItemMutationOutcome.ValidationFailed);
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

        var linkedReviews = await _context.Reviews
            .Where(r => r.MenuItemId == menuItem.Id)
            .ToListAsync();
        foreach (var review in linkedReviews)
        {
            review.MenuItemId = null;
        }

        var imageToDelete = menuItem.ImageUrl;
        _context.MenuItems.Remove(menuItem);
        try
        {
            await _context.SaveChangesAsync();
            DeleteImageFile(imageToDelete);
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
