using DishFinder.Models;

namespace DishFinder.Services;

/// <summary>
/// Encapsulates placed/incoming order queries, access checks, and status transitions.
/// </summary>
public interface IOrderService
{
    Task<List<Order>> GetPlacedOrdersAsync(string customerId);
    Task<OrderDetailsResult> GetOrderDetailsAsync(string orderCode, string userId, bool isAdmin, bool isVendor);
    Task<OrderStatusUpdateResult> UpdateOrderStatusAsync(int orderId, string nextStatus, string? userId, bool isAdmin, bool isVendor);
    Task<OrderDeleteResult> DeleteOrderAsync(int orderId, string? userId, bool isAdmin, bool isVendor);
}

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
    string? Message = null,
    string? OrderCode = null);

public enum OrderDeleteOutcome
{
    Succeeded,
    NotFound,
    Forbidden,
    InvalidStatus,
    Failed
}

public sealed record OrderDeleteResult(
    OrderDeleteOutcome Outcome,
    string? Message = null);
