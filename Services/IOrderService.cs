using DishFinder.Models;

namespace DishFinder.Services;

/// <summary>
/// Encapsulates placed/incoming order queries, access checks, and status transitions.
/// </summary>
public interface IOrderService
{
    Task<List<Order>> GetPlacedOrdersAsync(string customerId);
    Task<IncomingOrdersResult> GetIncomingOrdersAsync(string userId, bool isAdmin);
    Task<OrderDetailsResult> GetOrderDetailsAsync(int orderId, string userId, bool isAdmin, bool isVendor);
    Task<OrderStatusUpdateResult> UpdateOrderStatusAsync(int orderId, string nextStatus, string? userId, bool isAdmin, bool isVendor);
}

public sealed record IncomingOrdersResult(
    List<Order> Orders,
    bool VendorHasNoStall);

public enum OrderAccessStatus
{
    Found,
    NotFound,
    Forbidden
}

public sealed record OrderDetailsResult(
    OrderAccessStatus Status,
    Order? Order = null);

public enum OrderStatusUpdateOutcome
{
    Succeeded,
    NotFound,
    Forbidden,
    InvalidTransition,
    Failed
}

public sealed record OrderStatusUpdateResult(
    OrderStatusUpdateOutcome Outcome,
    string? Message = null);
