using DishFinder.Data;
using DishFinder.Models;

namespace DishFinder.Services;

/// <summary>
/// Encapsulates shopping cart session state and checkout order creation.
/// </summary>
public interface ICartService
{
    Task<CartAddResult> AddItemAsync(int menuItemId);
    Task<CartLoadResult> LoadCartAsync();
    void RemoveItem(int menuItemId);
    Task<CartCheckoutResult> CheckoutAsync(string? checkoutToken, ApplicationUser user);
}

public enum CartAddStatus
{
    Added,
    NotFound,
    SoldOut,
    MaxQuantityReached
}

public sealed record CartAddResult(
    CartAddStatus Status,
    int? StallId = null,
    string? ErrorMessage = null);

public sealed record CartLoadResult(
    List<CartItem> Items,
    string CheckoutToken,
    bool RemovedUnavailableItems);

public enum CartCheckoutStatus
{
    Succeeded,
    AlreadySubmitted,
    Failed
}

public sealed record CartCheckoutResult(
    CartCheckoutStatus Status,
    string? Message = null);
