using DishFinder.Models;
using DishFinder.ViewModels;

namespace DishFinder.Services;

/// <summary>
/// Encapsulates menu item queries, form preparation, CRUD, availability toggling, and delete guards.
/// </summary>
public interface IMenuItemService
{
    Task<MenuItemIndexResult> GetMenuItemsIndexAsync(MenuItemFilterRequest filter, string? userId, bool isAdmin, bool isVendor);
    Task<MenuItemAccessResult> GetMenuItemDetailsAsync(int id, string? userId, bool isAdmin, bool isVendor);
    Task<MenuItemCreateLoadResult> GetCreateFormAsync(string? userId, bool isAdmin);
    Task<MenuItemMutationResult> CreateMenuItemAsync(MenuItemFormViewModel model, string? userId, bool isAdmin, bool isVendor, bool baseModelStateValid);
    Task<MenuItemEditLoadResult> GetEditFormAsync(int id, string? userId, bool isAdmin, bool isVendor);
    Task<MenuItemMutationResult> UpdateMenuItemAsync(int id, MenuItemFormViewModel model, string? userId, bool isAdmin, bool isVendor, bool baseModelStateValid);
    Task<MenuItemMutationResult> ToggleAvailabilityAsync(int id, string? userId, bool isAdmin, bool isVendor);
    Task<MenuItemAccessResult> GetMenuItemForDeleteAsync(int id, string? userId, bool isAdmin, bool isVendor);
    Task<MenuItemDeleteResult> DeleteMenuItemAsync(int id, string? userId, bool isAdmin, bool isVendor);
}

public sealed record MenuItemFilterRequest(
    string? SearchQuery,
    string? SortBy,
    bool AvailableOnly,
    string? Location,
    List<int>? SelectedCuisines,
    decimal? MinPrice,
    decimal? MaxPrice);

public sealed record MenuItemIndexResult(
    MenuItemIndexViewModel ViewModel,
    bool VendorHasNoStall);

public enum MenuItemAccessStatus
{
    Found,
    NotFound,
    Forbidden
}

public sealed record MenuItemAccessResult(
    MenuItemAccessStatus Status,
    MenuItem? Item = null);

public enum MenuItemCreateLoadStatus
{
    Ready,
    NoStallsForAdmin,
    VendorHasNoStall
}

public sealed record MenuItemCreateLoadResult(
    MenuItemCreateLoadStatus Status,
    MenuItemFormViewModel? Model = null,
    string? ErrorMessage = null);

public sealed record MenuItemEditLoadResult(
    MenuItemAccessStatus Status,
    MenuItemFormViewModel? Model = null);

public enum MenuItemMutationOutcome
{
    Succeeded,
    NotFound,
    Forbidden,
    VendorHasNoStall,
    ValidationFailed,
    Failed
}

public sealed record MenuItemMutationResult(
    MenuItemMutationOutcome Outcome,
    string? Message = null,
    string? ValidationField = null);

public enum MenuItemDeleteOutcome
{
    Succeeded,
    NotFound,
    Forbidden,
    HasExistingOrders,
    Failed
}

public sealed record MenuItemDeleteResult(
    MenuItemDeleteOutcome Outcome,
    string? Message = null);
