using DishFinder.Models;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Services;

/// <summary>
/// EF Core implementation of <see cref="IOrderService"/>.
/// </summary>
public class OrderService : IOrderService
{
    private readonly DishFinderDbContext _context;

    public OrderService(DishFinderDbContext context)
    {
        _context = context;
    }

    public async Task<List<Order>> GetPlacedOrdersAsync(string customerId)
    {
        return await _context.Orders
            .AsNoTracking()
            .Where(o => o.CustomerId == customerId)
            .Include(o => o.Stall)
            .Include(o => o.OrderItems)
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();
    }

    public async Task<OrderDetailsResult> GetOrderDetailsAsync(string orderCode, string userId, bool isAdmin, bool isVendor)
    {
        var normalizedCode = orderCode.Trim().ToUpperInvariant();
        var order = await _context.Orders
            .AsNoTracking()
            .Include(o => o.Stall)
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.OrderCode == normalizedCode);

        if (order == null)
        {
            return new OrderDetailsResult(OrderAccessStatus.NotFound);
        }

        var isTheCustomer = order.CustomerId == userId;
        var canManage = CanManageStall(order.Stall?.OwnerId, userId, isAdmin, isVendor);
        if (!isTheCustomer && !canManage)
        {
            return new OrderDetailsResult(OrderAccessStatus.Forbidden);
        }

        return new OrderDetailsResult(OrderAccessStatus.Found, order);
    }

    public async Task<OrderStatusUpdateResult> UpdateOrderStatusAsync(
        int orderId,
        string nextStatus,
        string? userId,
        bool isAdmin,
        bool isVendor)
    {
        var order = await _context.Orders
            .Include(o => o.Stall)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            return new OrderStatusUpdateResult(OrderStatusUpdateOutcome.NotFound);
        }

        if (!CanManageStall(order.Stall?.OwnerId, userId, isAdmin, isVendor))
        {
            return new OrderStatusUpdateResult(OrderStatusUpdateOutcome.Forbidden);
        }

        if (!OrderStatus.CanTransition(order.Status, nextStatus))
        {
            return new OrderStatusUpdateResult(
                OrderStatusUpdateOutcome.InvalidTransition,
                $"Cannot change order #{order.OrderCode} from {order.Status} to {nextStatus}.",
                order.OrderCode);
        }

        order.Status = nextStatus;
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new OrderStatusUpdateResult(
                OrderStatusUpdateOutcome.Failed,
                $"Order #{order.OrderCode} was modified or removed. Please refresh and try again.",
                order.OrderCode);
        }
        catch (DbUpdateException)
        {
            return new OrderStatusUpdateResult(
                OrderStatusUpdateOutcome.Failed,
                $"Unable to save status change for order #{order.OrderCode}. Please try again.",
                order.OrderCode);
        }

        return new OrderStatusUpdateResult(
            OrderStatusUpdateOutcome.Succeeded,
            $"Order #{order.OrderCode} updated to {nextStatus}.",
            order.OrderCode);
    }

    public async Task<OrderDeleteResult> DeleteOrderAsync(int orderId, string? userId, bool isAdmin, bool isVendor)
    {
        var order = await _context.Orders
            .Include(o => o.Stall)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            return new OrderDeleteResult(OrderDeleteOutcome.NotFound);
        }

        if (!CanManageStall(order.Stall?.OwnerId, userId, isAdmin, isVendor))
        {
            return new OrderDeleteResult(OrderDeleteOutcome.Forbidden);
        }

        // Only allow removing finished orders so active customer orders cannot disappear unexpectedly
        if (order.Status != OrderStatus.Completed && order.Status != OrderStatus.Cancelled)
        {
            return new OrderDeleteResult(
                OrderDeleteOutcome.InvalidStatus,
                $"Only completed or cancelled orders can be deleted (Order #{order.OrderCode} is {order.Status}).");
        }

        _context.Orders.Remove(order);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new OrderDeleteResult(
                OrderDeleteOutcome.Failed,
                $"Order #{order.OrderCode} was modified or already deleted. Please refresh and try again.");
        }
        catch (DbUpdateException)
        {
            return new OrderDeleteResult(
                OrderDeleteOutcome.Failed,
                $"Unable to delete order #{order.OrderCode}. Please try again.");
        }

        return new OrderDeleteResult(
            OrderDeleteOutcome.Succeeded,
            $"Order #{order.OrderCode} was deleted.");
    }

    private static bool CanManageStall(string? ownerId, string? userId, bool isAdmin, bool isVendor)
    {
        if (isAdmin)
        {
            return true;
        }

        return isVendor && ownerId != null && !string.IsNullOrEmpty(userId) && ownerId == userId;
    }
}
