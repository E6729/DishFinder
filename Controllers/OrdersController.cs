using DishFinder.Extensions;
using DishFinder.Models;
using DishFinder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace DishFinder.Controllers
{
    [Authorize]
    public class OrdersController : Controller
    {
        private readonly DishFinderDbContext _context;
        private readonly StockService _stock;

        public OrdersController(DishFinderDbContext context, StockService stock)
        {
            _context = context;
            _stock = stock;
        }

        [Authorize(Roles = "Customer,Admin")]
        public async Task<IActionResult> MyOrders()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var orders = await _context.Orders
                .Where(o => o.CustomerId == userId)
                .Include(o => o.Stall)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();
            return View(orders);
        }

        [Authorize(Roles = "Vendor,Admin")]
        public async Task<IActionResult> Incoming(string? status, string? customerSearch)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            IQueryable<Order> query = _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.OrderItems);

            if (!User.IsInRole("Admin"))
            {
                query = query.Where(o => o.Stall!.OwnerId == userId);
            }

            // 2. Filter by Order Status (Comparing string to string)
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(o => o.Status == status);
            }

            // 3. Filter by Specific Account (Customer Name or Phone)
            // Added null checks to prevent the "Dereference of a possibly null reference" error
            if (!string.IsNullOrWhiteSpace(customerSearch))
            {
                var term = customerSearch.Trim();
                query = query.Where(o =>
                    (o.CustomerName != null && o.CustomerName.Contains(term)) ||
                    (o.CustomerPhone != null && o.CustomerPhone.Contains(term))
                );
            }

            // Pass the filters back to the view so the form remembers them
            ViewData["CurrentStatus"] = status;
            ViewData["CurrentCustomerSearch"] = customerSearch;

            var orders = await query
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();
            return View(orders);
        }

        public async Task<IActionResult> Details(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var order = await _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.OrderItems)
                    .ThenInclude(line => line.MenuItem)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();

            var isTheCustomer = order.CustomerId == userId;

            if (!isTheCustomer && !User.CanManage(order.Stall?.OwnerId)) return Forbid();

            return View(order);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Vendor,Admin")]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            var order = await _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound();
            }
            if (!User.CanManage(order.Stall?.OwnerId))
            {
                return Forbid();
            }

            if (!OrderStatus.CanTransition(order.Status, status))
            {
                TempData["Error"] = $"Cannot change order #{order.Id} from {order.Status} to {status}.";
                return RedirectToAction(nameof(Incoming));
            }

            var oldStatus = order.Status;
            order.Status = status;

            var isCancelling = !string.Equals(oldStatus, OrderStatus.Cancelled, StringComparison.Ordinal)
                               && string.Equals(status, OrderStatus.Cancelled, StringComparison.Ordinal);

            if (!isCancelling)
            {
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Order #{order.Id} updated to {status}.";
                return RedirectToAction(nameof(Incoming));
            }

            await using var tx = await _context.Database.BeginTransactionAsync();
            foreach (var line in order.OrderItems.Where(i => i.MenuItemId != null))
            {
                await _stock.RestoreAsync(line.MenuItemId!.Value, line.Quantity);
            }
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Success"] = $"Order #{order.Id} cancelled and stock restored.";
            return RedirectToAction(nameof(Incoming));
        }
    }
}