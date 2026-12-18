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
    private const long MaxImageBytes = 2 * 1024 * 1024;
    private const string StallImagesPrefix = "/images/stalls/";
    private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    // Display order for categories without changing existing database Cuisine IDs
    private static readonly string[] CategoryDisplayOrder =
    {
        "Campus Classic", "Rice Meals", "Silog", "Burgers & Sandwiches",
        "Chicken", "Noodles", "Pasta", "Snacks", "Street Food",
        "Dumplings & Siomai", "Seafood", "Desserts", "Beverages",
        "Coffee", "Milk Tea", "Waffles & Pancakes", "Variety"
    };

    internal static int GetCategorySortIndex(string name)
    {
        var index = Array.FindIndex(CategoryDisplayOrder, c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase));
        return index >= 0 ? index : int.MaxValue;
    }

    private readonly DishFinderDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _environment;

    public StallService(
        DishFinderDbContext context,
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment environment)
    {
        _context = context;
        _userManager = userManager;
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
            return "Stall image must be 2 MB or smaller.";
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
        var folderPath = Path.Combine(_environment.WebRootPath, "images", "stalls");
        Directory.CreateDirectory(folderPath);

        var fullPath = Path.Combine(folderPath, fileName);
        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return StallImagesPrefix + fileName;
    }

    private void DeleteImageFile(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)
            || !imageUrl.StartsWith(StallImagesPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Use only the file name so a stored path can never escape wwwroot/images/stalls
        var fileName = Path.GetFileName(imageUrl);
        if (string.IsNullOrWhiteSpace(fileName) || fileName == ".gitkeep")
        {
            return;
        }

        var fullPath = Path.Combine(_environment.WebRootPath, "images", "stalls", fileName);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }

    private static string? NormalizeOperatingDays(IEnumerable<string>? selectedDays)
    {
        if (selectedDays == null)
        {
            return null;
        }

        // Keep only canonical Mon-Sun codes in standard weekday order
        var chosen = selectedDays.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ordered = StallFormViewModel.AllDays.Where(chosen.Contains).ToArray();
        return ordered.Length == 0 ? null : string.Join(",", ordered);
    }

    private static List<string> ParseOperatingDays(string? storedDays)
    {
        if (string.IsNullOrWhiteSpace(storedDays))
        {
            return new List<string>();
        }

        var chosen = storedDays
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return StallFormViewModel.AllDays.Where(chosen.Contains).ToList();
    }

    private static void ValidateSchedule(TimeOnly? openingTime, TimeOnly? closingTime, List<StallValidationError> errors)
    {
        if (openingTime.HasValue != closingTime.HasValue)
        {
            var missingField = openingTime.HasValue
                ? nameof(StallFormViewModel.ClosingTime)
                : nameof(StallFormViewModel.OpeningTime);
            errors.Add(new StallValidationError(missingField, "Please enter both opening and closing times."));
            return;
        }

        if (openingTime.HasValue && closingTime.HasValue && closingTime.Value <= openingTime.Value)
        {
            errors.Add(new StallValidationError(
                nameof(StallFormViewModel.ClosingTime),
                "Closing time must be later than opening time."));
        }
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

        var trimmedSearch = string.IsNullOrWhiteSpace(filter.SearchQuery)
            ? null
            : filter.SearchQuery.Trim();
        var normalizedLocation = StallLocation.All.FirstOrDefault(l =>
            string.Equals(l, filter.Location?.Trim(), StringComparison.OrdinalIgnoreCase));

        var selected = (filter.SelectedCuisines ?? new List<int>())
            .Distinct()
            .ToList();

        var minPrice = filter.MinPrice;
        var maxPrice = filter.MaxPrice;

        IQueryable<Stall> query = _context.Stalls.AsNoTracking().Where(s => s.IsActive);

        // Merchants can browse all active stalls to order from other stalls;
        // edit/manage actions stay restricted to their own stall via CanManage.
        var vendorHasNoStall = false;

        if (trimmedSearch != null)
        {
            var termUpper = trimmedSearch.ToUpperInvariant();
            // Allow typing "Stall 1" as well as "1" or "12A"
            var stallNumberTerm = termUpper.StartsWith("STALL ", StringComparison.Ordinal)
                ? termUpper["STALL ".Length..].Trim()
                : termUpper;

            query = query.Where(s =>
                s.Name.ToUpper().Contains(termUpper)
                || (s.StallNumber != null && !string.IsNullOrEmpty(stallNumberTerm) && s.StallNumber.ToUpper().Contains(stallNumberTerm))
                || (s.Cuisine != null && s.Cuisine.Name.ToUpper().Contains(termUpper))
                || s.SubTags.Any(t => t.Name.ToUpper().Contains(termUpper))
                || s.MenuItems.Any(m => m.IsAvailable && m.Name.ToUpper().Contains(termUpper)));
        }

        if (normalizedLocation != null)
        {
            query = query.Where(s => s.Location == normalizedLocation);
        }

        if (selected.Count > 0)
        {
            query = query.Where(s =>
                (s.CuisineId.HasValue && selected.Contains(s.CuisineId.Value))
                || s.SubTags.Any(t => selected.Contains(t.Id)));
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
            AverageRating = s.Reviews
                .Average(r => (double?)r.Rating),
            ReviewCount = s.Reviews
                .Count(),
            ImageUrl = s.ImageUrl,
            StartingPrice = s.MenuItems
                .Where(m => m.IsAvailable)
                .Min(m => (decimal?)m.Price),
            OpeningTime = s.OpeningTime,
            ClosingTime = s.ClosingTime,
            OperatingDays = s.OperatingDays
        });

        if (normalizedSort is "top-rated" or "most-reviewed")
        {
            projected = projected.Where(s => s.ReviewCount > 0);
        }

        var searchLower = trimmedSearch?.ToLowerInvariant();
        IOrderedQueryable<StallListItemViewModel> ordered = normalizedSort switch
        {
            "top-rated" => projected
                .OrderBy(s => s.AverageRating == null ? 1 : 0)
                .ThenByDescending(s => s.AverageRating)
                .ThenByDescending(s => s.ReviewCount),
            "most-reviewed" => projected
                .OrderByDescending(s => s.ReviewCount)
                .ThenBy(s => s.AverageRating == null ? 1 : 0)
                .ThenByDescending(s => s.AverageRating),
            "name" => projected.OrderBy(s => s.Name),
            "name-desc" => projected.OrderByDescending(s => s.Name),
            _ when !string.IsNullOrEmpty(searchLower) => projected
                .OrderBy(s => s.Name.ToLower() == searchLower ? 0
                    : s.Name.ToLower().StartsWith(searchLower) ? 1
                    : s.Name.ToLower().Contains(searchLower) ? 2 : 3),
            _ when normalizedPriceSort == "asc" => projected
                .OrderBy(s => s.StartingPrice == null ? 1 : 0)
                .ThenBy(s => s.StartingPrice),
            _ when normalizedPriceSort == "desc" => projected
                .OrderBy(s => s.StartingPrice == null ? 1 : 0)
                .ThenByDescending(s => s.StartingPrice),
            _ => projected.OrderBy(s => s.Id)
        };

        var applyPriceAsTieBreaker = normalizedSort != "relevance" || !string.IsNullOrEmpty(searchLower);
        if (applyPriceAsTieBreaker && normalizedPriceSort == "asc")
        {
            ordered = ordered
                .ThenBy(s => s.StartingPrice == null ? 1 : 0)
                .ThenBy(s => s.StartingPrice);
        }
        else if (applyPriceAsTieBreaker && normalizedPriceSort == "desc")
        {
            ordered = ordered
                .ThenBy(s => s.StartingPrice == null ? 1 : 0)
                .ThenByDescending(s => s.StartingPrice);
        }

        var stalls = await ordered
            .ThenBy(s => s.Name)
            .ThenBy(s => s.Id)
            .ToListAsync();

        var rawCuisines = await _context.Cuisines
            .AsNoTracking()
            .Select(c => new CuisineOptionViewModel
            {
                Id = c.Id,
                Name = c.Name
            })
            .ToListAsync();

        var availableCuisines = rawCuisines
            .OrderBy(c => GetCategorySortIndex(c.Name))
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var viewModel = new StallIndexViewModel
        {
            SearchQuery = trimmedSearch,
            SortBy = normalizedSort,
            PriceSort = normalizedPriceSort,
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

    public async Task<ManageStallsViewModel> GetManagedStallsAsync(string userId)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return new ManageStallsViewModel();
        }

        // Always filter by the signed-in owner's ID on the server
        var stalls = await _context.Stalls
            .AsNoTracking()
            .Where(s => s.IsActive && s.OwnerId == userId)
            .OrderBy(s => s.Name)
            .ThenBy(s => s.Id)
            .Select(s => new ManagedStallItemViewModel
            {
                Id = s.Id,
                Name = s.Name,
                ImageUrl = s.ImageUrl,
                StallNumber = s.StallNumber,
                Location = s.Location,
                MenuItemCount = s.MenuItems.Count(),
                OrderCount = _context.Orders.Count(o => o.StallId == s.Id
                    && (o.Status == OrderStatus.Pending
                        || o.Status == OrderStatus.Preparing
                        || o.Status == OrderStatus.Ready))
            })
            .ToListAsync();

        return new ManageStallsViewModel { Stalls = stalls };
    }

    public async Task<StallDashboardLoadResult> GetStallDashboardAsync(
        int id,
        string? tab,
        string? userId,
        bool isAdmin,
        bool isVendor)
    {
        var stall = await _context.Stalls
            .AsNoTracking()
            .Include(s => s.Cuisine)
            .Include(s => s.SubTags)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (stall == null || !stall.IsActive)
        {
            return new StallDashboardLoadResult(StallAccessStatus.NotFound);
        }

        if (!CanManage(stall.OwnerId, userId, isAdmin, isVendor))
        {
            return new StallDashboardLoadResult(StallAccessStatus.Forbidden);
        }

        var normalizedTab = tab?.ToLowerInvariant() switch
        {
            "orders" => "orders",
            "settings" => "settings",
            _ => "menu"
        };

        var tags = new List<string>();
        if (!string.IsNullOrWhiteSpace(stall.Cuisine?.Name))
        {
            tags.Add(stall.Cuisine.Name);
        }
        tags.AddRange(stall.SubTags
            .Where(t => !stall.CuisineId.HasValue || t.Id != stall.CuisineId.Value)
            .OrderBy(t => GetCategorySortIndex(t.Name))
            .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Take(StallFormViewModel.MaxSubTags)
            .Select(t => t.Name));

        var reviewQuery = _context.Reviews
            .AsNoTracking()
            .Where(r => r.StallId == stall.Id);
        var reviewCount = await reviewQuery.CountAsync();
        double? averageRating = reviewCount > 0
            ? await reviewQuery.AverageAsync(r => (double)r.Rating)
            : null;

        var model = new StallDashboardViewModel
        {
            StallId = stall.Id,
            Name = stall.Name,
            Description = stall.Description,
            ImageUrl = stall.ImageUrl,
            StallNumber = stall.StallNumber,
            Location = stall.Location,
            Tags = tags,
            StartingPrice = await _context.MenuItems
                .AsNoTracking()
                .Where(m => m.StallId == stall.Id && m.IsAvailable)
                .MinAsync(m => (decimal?)m.Price),
            FormattedOpeningHours = new StallListItemViewModel
            {
                OperatingDays = stall.OperatingDays,
                OpeningTime = stall.OpeningTime,
                ClosingTime = stall.ClosingTime
            }.FormattedOpeningHours,
            AverageRating = averageRating,
            ReviewCount = reviewCount,
            ActiveTab = normalizedTab,
            MenuItemCount = await _context.MenuItems.AsNoTracking().CountAsync(m => m.StallId == stall.Id),
            OrderCount = await _context.Orders.AsNoTracking().CountAsync(o => o.StallId == stall.Id
                && (o.Status == OrderStatus.Pending
                    || o.Status == OrderStatus.Preparing
                    || o.Status == OrderStatus.Ready))
        };

        if (normalizedTab == "menu")
        {
            model.MenuItems = await _context.MenuItems
                .AsNoTracking()
                .Where(m => m.StallId == stall.Id)
                .OrderByDescending(m => m.IsAvailable)
                .ThenBy(m => m.Name)
                .Select(m => new DashboardMenuItemViewModel
                {
                    Id = m.Id,
                    Name = m.Name,
                    Price = m.Price,
                    Description = m.Description,
                    IsAvailable = m.IsAvailable,
                    ImageUrl = m.ImageUrl
                })
                .ToListAsync();
        }
        else if (normalizedTab == "orders")
        {
            model.Orders = await _context.Orders
                .AsNoTracking()
                .Where(o => o.StallId == stall.Id)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();
        }
        else if (normalizedTab == "settings")
        {
            var form = new StallFormViewModel
            {
                Id = stall.Id,
                Name = stall.Name,
                Description = stall.Description,
                StallNumber = stall.StallNumber,
                Location = stall.Location,
                CuisineId = stall.CuisineId,
                SelectedSubTagIds = stall.SubTags.Select(t => t.Id).ToList(),
                OwnerId = stall.OwnerId,
                ImageUrl = stall.ImageUrl,
                OpeningTime = stall.OpeningTime,
                ClosingTime = stall.ClosingTime,
                SelectedDays = ParseOperatingDays(stall.OperatingDays)
            };
            await PopulateFormOptionsAsync(form, isAdmin);
            model.SettingsForm = form;
        }

        return new StallDashboardLoadResult(StallAccessStatus.Found, model);
    }

    public async Task<StallAccessResult> GetStallDetailsAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var stall = await _context.Stalls
            .AsNoTracking()
            .Include(s => s.Cuisine)
            .Include(s => s.SubTags)
            .Include(s => s.MenuItems)
            .Include(s => s.Reviews)
            .FirstOrDefaultAsync(m => m.Id == id);

        var canManage = stall != null && CanManage(stall.OwnerId, userId, isAdmin, isVendor);
        if (stall == null || (!stall.IsActive && !canManage))
        {
            return new StallAccessResult(StallAccessStatus.NotFound);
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
            .ToListAsync();
        model.CuisineOptions = cuisines
            .OrderBy(c => GetCategorySortIndex(c.Name))
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .Select(c => new SelectListItem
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

    private async Task<List<Cuisine>> ValidateAndLoadSubTagsAsync(
        int? mainCuisineId,
        List<int>? selectedIds,
        List<StallValidationError> errors)
    {
        var distinctIds = (selectedIds ?? new List<int>())
            .Distinct()
            .Where(id => !mainCuisineId.HasValue || id != mainCuisineId.Value)
            .ToList();

        if (distinctIds.Count > StallFormViewModel.MaxSubTags)
        {
            errors.Add(new StallValidationError(
                nameof(StallFormViewModel.SelectedSubTagIds),
                $"You can select up to {StallFormViewModel.MaxSubTags} sub categories."));
            return new List<Cuisine>();
        }

        if (distinctIds.Count == 0)
        {
            return new List<Cuisine>();
        }

        var found = await _context.Cuisines
            .Where(c => distinctIds.Contains(c.Id))
            .ToListAsync();

        if (found.Count != distinctIds.Count)
        {
            errors.Add(new StallValidationError(
                nameof(StallFormViewModel.SelectedSubTagIds),
                "One or more selected sub categories do not exist."));
        }

        return found;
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
            errors.Add(new StallValidationError(nameof(model.CuisineId), "Selected category does not exist."));
        }

        var subTags = await ValidateAndLoadSubTagsAsync(model.CuisineId, model.SelectedSubTagIds, errors);

        var ownerId = string.IsNullOrWhiteSpace(model.OwnerId) ? null : model.OwnerId;
        if (ownerId != null)
        {
            var owner = await _userManager.FindByIdAsync(ownerId);
            if (owner == null || !await _userManager.IsInRoleAsync(owner, "Vendor"))
            {
                errors.Add(new StallValidationError(nameof(model.OwnerId), "Selected merchant does not exist."));
            }
        }

        ValidateSchedule(model.OpeningTime, model.ClosingTime, errors);
        var imageError = ValidateImageFile(model.ImageFile);
        if (imageError != null)
        {
            errors.Add(new StallValidationError(nameof(model.ImageFile), imageError));
        }

        if (!baseModelStateValid || errors.Count > 0)
        {
            return new StallMutationResult(StallMutationOutcome.ValidationFailed, errors);
        }

        var savedImageUrl = model.ImageFile != null
            ? await SaveImageFileAsync(model.ImageFile)
            : null;

        var stall = new Stall
        {
            Name = model.Name,
            Description = model.Description,
            StallNumber = model.StallNumber,
            Location = model.Location,
            CuisineId = model.CuisineId,
            SubTags = subTags,
            OwnerId = ownerId,
            ImageUrl = savedImageUrl,
            OpeningTime = model.OpeningTime,
            ClosingTime = model.ClosingTime,
            OperatingDays = NormalizeOperatingDays(model.SelectedDays)
        };

        _context.Add(stall);
        try
        {
            await _context.SaveChangesAsync();
            return new StallMutationResult(StallMutationOutcome.Succeeded);
        }
        catch (DbUpdateException)
        {
            DeleteImageFile(savedImageUrl);
            errors.Add(new StallValidationError(
                nameof(model.StallNumber),
                "Unable to save stall. The stall number may already be in use."));
            return new StallMutationResult(StallMutationOutcome.ValidationFailed, errors);
        }
    }

    public async Task<StallEditLoadResult> GetStallForEditAsync(int id, string? userId, bool isAdmin, bool isVendor)
    {
        var stall = await _context.Stalls
            .Include(s => s.SubTags)
            .FirstOrDefaultAsync(s => s.Id == id);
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
            SelectedSubTagIds = stall.SubTags.Select(t => t.Id).ToList(),
            OwnerId = stall.OwnerId,
            ImageUrl = stall.ImageUrl,
            OpeningTime = stall.OpeningTime,
            ClosingTime = stall.ClosingTime,
            SelectedDays = ParseOperatingDays(stall.OperatingDays)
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
        var existing = await _context.Stalls
            .Include(s => s.SubTags)
            .FirstOrDefaultAsync(s => s.Id == id);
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
            errors.Add(new StallValidationError(nameof(model.CuisineId), "Selected category does not exist."));
        }

        var subTags = await ValidateAndLoadSubTagsAsync(model.CuisineId, model.SelectedSubTagIds, errors);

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

        ValidateSchedule(model.OpeningTime, model.ClosingTime, errors);
        var imageError = ValidateImageFile(model.ImageFile);
        if (imageError != null)
        {
            errors.Add(new StallValidationError(nameof(model.ImageFile), imageError));
        }

        if (!baseModelStateValid || errors.Count > 0)
        {
            // Keep the existing preview visible when returning validation errors
            model.ImageUrl = existing.ImageUrl;
            return new StallMutationResult(StallMutationOutcome.ValidationFailed, errors);
        }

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
        existing.Description = model.Description;
        existing.CuisineId = model.CuisineId;
        existing.SubTags.Clear();
        foreach (var tag in subTags)
        {
            existing.SubTags.Add(tag);
        }
        existing.OpeningTime = model.OpeningTime;
        existing.ClosingTime = model.ClosingTime;
        existing.OperatingDays = NormalizeOperatingDays(model.SelectedDays);
        if (isAdmin)
        {
            existing.StallNumber = model.StallNumber;
            existing.Location = model.Location;
            existing.OwnerId = string.IsNullOrWhiteSpace(model.OwnerId) ? null : model.OwnerId;
        }

        try
        {
            await _context.SaveChangesAsync();
            if (newImageUrl != null || model.RemoveImage)
            {
                DeleteImageFile(oldImageUrl);
            }
            return new StallMutationResult(StallMutationOutcome.Succeeded);
        }
        catch (DbUpdateException)
        {
            DeleteImageFile(newImageUrl);
            model.ImageUrl = oldImageUrl;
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
            var stallReviews = await _context.Reviews
                .Where(r => r.StallId == stall.Id)
                .ToListAsync();
            if (stallReviews.Count > 0)
            {
                _context.Reviews.RemoveRange(stallReviews);
            }
            if (stall.MenuItems.Count > 0)
            {
                _context.MenuItems.RemoveRange(stall.MenuItems);
            }
            _context.Stalls.Remove(stall);
            message = $"Stall \"{stall.Name}\" was deleted.";
        }

        var imageToDelete = !hasOrders ? stall.ImageUrl : null;
        try
        {
            await _context.SaveChangesAsync();
            DeleteImageFile(imageToDelete);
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
