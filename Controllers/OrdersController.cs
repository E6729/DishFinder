using DishFinder.Extensions;
using DishFinder.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace DishFinder.Controllers
{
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
            // TODO: orders where CustomerId == userId, Include(o => o.Stall) and Include(o => o.OrderItems),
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
            // TODO: start from _context.Orders.Include(Stall).Include(OrderItems)
            IQueryable<Order> query = _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.OrderItems);
            // TODO: if not Admin, filter with .Where(o => o.Stall!.OwnerId == userId)
            //       Do the filtering in the query, not in the view, so other stalls' data never leaves the database.
            if (!User.IsInRole("Admin"))
            {
                query = query.Where(o => o.Stall!.OwnerId == userId);
            }
            // TODO: newest first
            var orders = await query
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();
            return View(Incoming);
        }

        public async Task<IActionResult> Details(int id)
        {
            var order = await _context.Orders
                .Include(o => o.Stall)
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var isTheCustomer = order.CustomerId == userId;

            if (!isTheCustomer && !User.CanManage(order.Stall?.OwnerId)) return Forbid();

            return View(order);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Vendor,Admin")]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            // TODO: load the order with its Stall
            var order = await _context.Orders
                .Include(o => o.Stall)
                .FirstOrDefaultAsync(o => o.Id == id);
            if(order == null)
            {
                return NotFound();
            }
            // TODO: !User.CanManage(order.Stall?.OwnerId) -> Forbid()
            if (!User.CanManage(order.Stall?.OwnerId))
            {
                return Forbid();
            }
            // TODO: only accept a status that is one of your OrderStatus constants
            if (!OrderStatus.All.Contains(status))
            {
                return BadRequest();
            }
            // TODO: save, then redirect back to Incoming
            order.Status = status;
            await _context.SaveChangesAsync();

            return View(Incoming);
        }
    }
}
