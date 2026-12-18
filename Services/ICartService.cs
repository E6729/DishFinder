using DishFinder.Data;
using DishFinder.Models;
using DishFinder.ViewModels;

namespace DishFinder.Services;

/// <summary>
/// Encapsulates shopping cart session state and checkout order creation.
/// </summary>
public interface ICartService
{
    int GetCartItemCount();
    Task<CartAddResult> AddItemAsync(int menuItemId, string? userId);
    Task<CartLoadResult> LoadCartAsync(string? userId);
    void DecrementItem(int menuItemId);
    void RemoveItem(int menuItemId);
    Task<CartCheckoutResult> CheckoutAsync(string? checkoutToken, ApplicationUser user);
}

public enum CartAddStatus
{
    Added,
    NotFound,
    SoldOut,
    OwnStallBlocked,
    MaxQuantityReached
}

public sealed record CartAddResult(
    CartAddStatus Status,
    int? StallId = null,
    string? ErrorMessage = null);

public sealed record CartLoadResult(
    CartViewModel ViewModel,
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
