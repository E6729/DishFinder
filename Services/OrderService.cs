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

    public async Task<IncomingOrdersResult> GetIncomingOrdersAsync(string userId, bool isAdmin)
    {
        IQueryable<Order> query = _context.Orders
            .AsNoTracking()
            .Include(o => o.Stall)
            .Include(o => o.OrderItems);

        var vendorHasNoStall = false;
        if (!isAdmin)
        {
            var hasAssignedStall = await _context.Stalls
                .AsNoTracking()
                .AnyAsync(s => s.IsActive && s.OwnerId == userId);
            vendorHasNoStall = !hasAssignedStall;

            // Filter at the database level so other stalls' orders never leave SQL Server
            query = query.Where(o => o.Stall != null && o.Stall.OwnerId == userId);
        }

        var orders = await query
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();

        return new IncomingOrdersResult(orders, vendorHasNoStall);
    }

    public async Task<OrderDetailsResult> GetOrderDetailsAsync(int orderId, string userId, bool isAdmin, bool isVendor)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .Include(o => o.Stall)
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.Id == orderId);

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
                $"Cannot change order #{order.Id} from {order.Status} to {nextStatus}.");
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
                $"Order #{order.Id} was modified or removed. Please refresh and try again.");
        }
        catch (DbUpdateException)
        {
            return new OrderStatusUpdateResult(
                OrderStatusUpdateOutcome.Failed,
                $"Unable to save status change for order #{order.Id}. Please try again.");
        }

        return new OrderStatusUpdateResult(
            OrderStatusUpdateOutcome.Succeeded,
            $"Order #{order.Id} updated to {nextStatus}.");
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
