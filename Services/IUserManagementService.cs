using DishFinder.ViewModels;

namespace DishFinder.Services;

/// <summary>
/// Encapsulates admin user listing and Merchant/Customer role management.
/// </summary>
public interface IUserManagementService
{
    Task<List<UserListItemViewModel>> GetAllUsersAsync();
    Task<UserRoleChangeResult> PromoteToVendorAsync(string userId, string? actingAdminId);
    Task<UserRoleChangeResult> DemoteToCustomerAsync(string userId, string? actingAdminId);
}

public enum UserRoleChangeOutcome
{
    Succeeded,
    NoChange,
    NotFound,
    Failed
}

public sealed record UserRoleChangeResult(
    UserRoleChangeOutcome Outcome,
    string? Message = null);
