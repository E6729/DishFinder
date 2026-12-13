using DishFinder.Extensions;
using DishFinder.Models;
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

        public OrdersController(DishFinderDbContext context)
        {
            _context = context;
        }

        [Authorize(Roles = "Customer,Admin")]
        public async Task<IActionResult> MyOrders()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Challenge();
            // orders where CustomerId == userId, Include(o => o.Stall) and Include(o => o.OrderItems),
            //       newest first (OrderByDescending on OrderDate)
            var orders = await _context.Orders
                .Where(o => o.CustomerId == userId)
                .Include(o => o.Stall)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();
            return View(orders);
        }

        [Authorize(Roles = "Vendor,Admin")]
        public async Task<IActionResult> Incoming()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Challenge();
            //start from _context.Orders.Include(Stall).Include(OrderItems)
            IQueryable<Order> query = _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.OrderItems);
            //if not Admin, filter with .Where(o => o.Stall!.OwnerId == userId)
            //       Do the filtering in the query, not in the view, so other stalls' data never leaves the database.
            if (!User.IsInRole("Admin"))
            {
                var hasAssignedStall = await _context.Stalls
                    .AsNoTracking()
                    .AnyAsync(s => s.IsActive && s.OwnerId == userId);
                ViewData["VendorHasNoStall"] = !hasAssignedStall;
                query = query.Where(o => o.Stall != null && o.Stall.OwnerId == userId);
            }
            //newest first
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
            //load the order with its Stall
            var order = await _context.Orders
                .Include(o => o.Stall)
                .FirstOrDefaultAsync(o => o.Id == id);
            if(order == null)
            {
                return NotFound();
            }
            if (!User.CanManage(order.Stall?.OwnerId))
            {
                return Forbid();
            }
            //only accept a valid next status transition
            if (!OrderStatus.CanTransition(order.Status, status))
            {
                TempData["Error"] = $"Cannot change order #{order.Id} from {order.Status} to {status}.";
                return RedirectToAction(nameof(Incoming));
            }
            //save, then redirect back to Incoming
            order.Status = status;
            await _context.SaveChangesAsync();
            TempData["Success"] = $"Order #{order.Id} updated to {status}.";

            return RedirectToAction(nameof(Incoming));
        }
    }
}
