using DishFinder.Data;
using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Services;

public class AdminService : IAdminService
{
    private readonly DishFinderDbContext _context;
    private readonly IUserManagementService _userManagementService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _environment;

    public AdminService(
        DishFinderDbContext context,
        IUserManagementService userManagementService,
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment environment)
    {
        _context = context;
        _userManagementService = userManagementService;
        _userManager = userManager;
        _environment = environment;
    }

    private static string NormalizeTab(string? tab) => tab?.Trim().ToLowerInvariant() switch
    {
        "menu" => "menu",
        "users" => "users",
        "orders" => "orders",
        "settings" => "settings",
        _ => "stalls"
    };

    public async Task<AdminPanelViewModel> GetAdminPanelAsync(string? tab)
    {
        var activeTab = NormalizeTab(tab);

        var model = new AdminPanelViewModel
        {
            ActiveTab = activeTab,
            StallCount = await _context.Stalls.AsNoTracking().CountAsync(),
            MenuItemCount = await _context.MenuItems.AsNoTracking().CountAsync(),
            UserCount = await _context.Users.AsNoTracking().CountAsync(),
            OrderCount = await _context.Orders.AsNoTracking().CountAsync()
        };

        switch (activeTab)
        {
            case "stalls":
                await LoadStallsAsync(model);
                break;
            case "menu":
                await LoadMenuItemsAsync(model);
                break;
            case "users":
                model.Users = (await _userManagementService.GetAllUsersAsync()).ToList();
                break;
            case "orders":
                model.Orders = await _context.Orders
                    .AsNoTracking()
                    .Include(o => o.Stall)
                    .Include(o => o.OrderItems)
                    .OrderByDescending(o => o.OrderDate)
                    .ThenByDescending(o => o.Id)
                    .ToListAsync();
                break;
        }

        return model;
    }

    private async Task LoadStallsAsync(AdminPanelViewModel model)
    {
        var rawStalls = await _context.Stalls
            .AsNoTracking()
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.StallNumber,
                s.Location,
                CuisineName = s.Cuisine != null ? s.Cuisine.Name : null,
                s.ImageUrl,
                s.OwnerId,
                s.IsActive,
                MenuItemCount = s.MenuItems.Count
            })
            .ToListAsync();

        var orderCounts = await _context.Orders
            .AsNoTracking()
            .GroupBy(o => o.StallId)
            .Select(g => new { StallId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.StallId, x => x.Count);

        var ownerIds = rawStalls
            .Where(s => !string.IsNullOrEmpty(s.OwnerId))
            .Select(s => s.OwnerId!)
            .Distinct()
            .ToList();

        var owners = ownerIds.Count > 0
            ? await _context.Users
                .AsNoTracking()
                .Where(u => ownerIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FirstName, u.MiddleName, u.LastName, u.Email })
                .ToDictionaryAsync(
                    u => u.Id,
                    u =>
                    {
                        var full = string.Join(" ", new[] { u.FirstName, u.MiddleName, u.LastName }.Where(p => !string.IsNullOrWhiteSpace(p)));
                        return !string.IsNullOrWhiteSpace(full) ? full : (u.Email ?? "Assigned");
                    })
            : new Dictionary<string, string>();

        model.Stalls = rawStalls
            .Select(s => new AdminStallRowViewModel
            {
                Id = s.Id,
                Name = s.Name,
                StallNumber = s.StallNumber,
                Location = s.Location,
                CuisineName = s.CuisineName,
                ImageUrl = s.ImageUrl,
                OwnerDisplay = !string.IsNullOrEmpty(s.OwnerId) && owners.TryGetValue(s.OwnerId, out var owner)
                    ? owner
                    : null,
                IsActive = s.IsActive,
                MenuItemCount = s.MenuItemCount,
                OrderCount = orderCounts.TryGetValue(s.Id, out var cnt) ? cnt : 0
            })
            .OrderByDescending(s => s.IsActive)
            .ThenBy(s => s.StallNumber == null ? 1 : 0)
            .ThenBy(s => int.TryParse(s.StallNumber, out var n) ? n : int.MaxValue)
            .ThenBy(s => s.StallNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task LoadMenuItemsAsync(AdminPanelViewModel model)
    {
        model.MenuItems = await _context.MenuItems
            .AsNoTracking()
            .Where(m => m.Stall != null)
            .Select(m => new AdminMenuItemRowViewModel
            {
                Id = m.Id,
                Name = m.Name,
                Price = m.Price,
                IsAvailable = m.IsAvailable,
                ImageUrl = m.ImageUrl,
                StallId = m.Stall!.Id,
                StallName = m.Stall.Name,
                StallNumber = m.Stall.StallNumber,
                StallIsActive = m.Stall.IsActive
            })
            .OrderByDescending(m => m.StallIsActive)
            .ThenBy(m => m.StallName)
            .ThenByDescending(m => m.IsAvailable)
            .ThenBy(m => m.Name)
            .ToListAsync();
    }

    public async Task<AdminResetResult> ResetDatabaseAsync(string adminUserId, string? confirmationPhrase, string? password)
    {
        if (!string.Equals(confirmationPhrase?.Trim(), "RESET", StringComparison.Ordinal))
        {
            return new AdminResetResult(false, "Please type RESET in all caps to confirm.");
        }

        if (string.IsNullOrEmpty(password))
        {
            return new AdminResetResult(false, "Please enter your Admin password to confirm.");
        }

        var adminUser = await _userManager.FindByIdAsync(adminUserId);
        if (adminUser == null || !await _userManager.IsInRoleAsync(adminUser, "Admin"))
        {
            return new AdminResetResult(false, "Unable to verify your Admin account.");
        }

        if (!await _userManager.CheckPasswordAsync(adminUser, password))
        {
            return new AdminResetResult(false, "Incorrect password. Database was not reset.");
        }

        try
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _context.Database.BeginTransactionAsync();

                var adminRoleIds = await _context.Roles
                    .Where(r => r.Name == "Admin")
                    .Select(r => r.Id)
                    .ToListAsync();

                var adminUserIds = await _context.UserRoles
                    .Where(ur => adminRoleIds.Contains(ur.RoleId))
                    .Select(ur => ur.UserId)
                    .Distinct()
                    .ToListAsync();

                // Always keep the caller even if role resolution returned unexpectedly empty
                if (!adminUserIds.Contains(adminUserId))
                {
                    adminUserIds.Add(adminUserId);
                }

                // Delete in FK-safe order; Cuisines, Roles, and Admin accounts stay intact
                await _context.OrderItems.ExecuteDeleteAsync();
                await _context.Orders.ExecuteDeleteAsync();
                await _context.Reviews.ExecuteDeleteAsync();
                await _context.Database.ExecuteSqlRawAsync("DELETE FROM [StallSubTags]");
                await _context.MenuItems.ExecuteDeleteAsync();
                await _context.Stalls.ExecuteDeleteAsync();

                await _context.UserRoles.Where(ur => !adminUserIds.Contains(ur.UserId)).ExecuteDeleteAsync();
                await _context.UserClaims.Where(uc => !adminUserIds.Contains(uc.UserId)).ExecuteDeleteAsync();
                await _context.UserLogins.Where(ul => !adminUserIds.Contains(ul.UserId)).ExecuteDeleteAsync();
                await _context.UserTokens.Where(ut => !adminUserIds.Contains(ut.UserId)).ExecuteDeleteAsync();
                await _context.Users.Where(u => !adminUserIds.Contains(u.Id)).ExecuteDeleteAsync();

                await tx.CommitAsync();
            });
        }
        catch (Exception)
        {
            return new AdminResetResult(false, "Unable to reset the database right now. No changes were committed.");
        }

        ClearUploadFolder("stalls");
        ClearUploadFolder("menuitems");

        return new AdminResetResult(true, "Database reset complete. Admin accounts, roles, and food categories were kept.");
    }

    private void ClearUploadFolder(string folderName)
    {
        if (string.IsNullOrEmpty(_environment.WebRootPath)) return;
        var dir = Path.Combine(_environment.WebRootPath, "images", folderName);
        if (!Directory.Exists(dir)) return;

        foreach (var file in Directory.EnumerateFiles(dir))
        {
            if (string.Equals(Path.GetFileName(file), ".gitkeep", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            try
            {
                File.Delete(file);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
