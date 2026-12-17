using DishFinder.Data;
using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Services;

/// <summary>
/// Identity and EF Core implementation of <see cref="IUserManagementService"/>.
/// </summary>
public class UserManagementService : IUserManagementService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly DishFinderDbContext _context;

    public UserManagementService(UserManager<ApplicationUser> userManager, DishFinderDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    public async Task<List<UserListItemViewModel>> GetAllUsersAsync()
    {
        var users = await _userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.Email)
            .ToListAsync();

        var model = new List<UserListItemViewModel>();
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            model.Add(new UserListItemViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? user.UserName ?? "",
                Roles = roles
            });
        }

        return model;
    }

    public async Task<UserRoleChangeResult> PromoteToVendorAsync(string userId, string? actingAdminId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new UserRoleChangeResult(UserRoleChangeOutcome.NotFound);
        }

        if (userId == actingAdminId)
        {
            return new UserRoleChangeResult(UserRoleChangeOutcome.Failed, "You cannot change your own role.");
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return new UserRoleChangeResult(UserRoleChangeOutcome.NotFound);
        }

        var adminGuard = await ValidateNotAdminAsync(user);
        if (adminGuard != null)
        {
            return adminGuard;
        }

        if (await _userManager.IsInRoleAsync(user, "Vendor"))
        {
            return new UserRoleChangeResult(UserRoleChangeOutcome.NoChange);
        }

        var addResult = await _userManager.AddToRoleAsync(user, "Vendor");
        if (addResult.Succeeded)
        {
            if (await _userManager.IsInRoleAsync(user, "Customer"))
            {
                await _userManager.RemoveFromRoleAsync(user, "Customer");
            }
            await _userManager.UpdateSecurityStampAsync(user);
            return new UserRoleChangeResult(
                UserRoleChangeOutcome.Succeeded,
                $"{user.Email} has been promoted to Merchant.");
        }

        return new UserRoleChangeResult(UserRoleChangeOutcome.Failed, "Unable to promote user to Merchant.");
    }

    public async Task<UserRoleChangeResult> DemoteToCustomerAsync(string userId, string? actingAdminId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new UserRoleChangeResult(UserRoleChangeOutcome.NotFound);
        }

        if (userId == actingAdminId)
        {
            return new UserRoleChangeResult(UserRoleChangeOutcome.Failed, "You cannot change your own role.");
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return new UserRoleChangeResult(UserRoleChangeOutcome.NotFound);
        }

        var adminGuard = await ValidateNotAdminAsync(user);
        if (adminGuard != null)
        {
            return adminGuard;
        }

        if (!await _userManager.IsInRoleAsync(user, "Vendor"))
        {
            return new UserRoleChangeResult(UserRoleChangeOutcome.NoChange);
        }

        // Keep stall unassignment and Identity role updates atomic (shared scoped DbContext)
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var ownedStalls = await _context.Stalls
                .Where(s => s.OwnerId == user.Id)
                .ToListAsync();
            foreach (var stall in ownedStalls)
            {
                stall.OwnerId = null;
            }
            await _context.SaveChangesAsync();

            var removeResult = await _userManager.RemoveFromRoleAsync(user, "Vendor");
            if (!removeResult.Succeeded)
            {
                await transaction.RollbackAsync();
                return new UserRoleChangeResult(UserRoleChangeOutcome.Failed, "Unable to demote user to Customer.");
            }

            if (!await _userManager.IsInRoleAsync(user, "Customer"))
            {
                var addCustomerResult = await _userManager.AddToRoleAsync(user, "Customer");
                if (!addCustomerResult.Succeeded)
                {
                    await transaction.RollbackAsync();
                    return new UserRoleChangeResult(UserRoleChangeOutcome.Failed, "Unable to assign Customer role.");
                }
            }

            var stampResult = await _userManager.UpdateSecurityStampAsync(user);
            if (!stampResult.Succeeded)
            {
                await transaction.RollbackAsync();
                return new UserRoleChangeResult(UserRoleChangeOutcome.Failed, "Unable to refresh user session state.");
            }

            await transaction.CommitAsync();
            return new UserRoleChangeResult(
                UserRoleChangeOutcome.Succeeded,
                $"{user.Email} has been demoted to Customer and unassigned from their stall(s).");
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            return new UserRoleChangeResult(
                UserRoleChangeOutcome.Failed,
                "Unable to demote user and unassign their stall(s). Please try again.");
        }
    }

    private async Task<UserRoleChangeResult?> ValidateNotAdminAsync(ApplicationUser user)
    {
        if (!await _userManager.IsInRoleAsync(user, "Admin"))
        {
            return null;
        }

        var admins = await _userManager.GetUsersInRoleAsync("Admin");
        var message = admins.Count <= 1
            ? "Cannot remove or change the last Admin."
            : "Admin roles cannot be changed here.";

        return new UserRoleChangeResult(UserRoleChangeOutcome.Failed, message);
    }
}
