using DishFinder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DishFinder.Controllers
{
    [Authorize]
    public class OrdersController : Controller
    {
        private readonly IOrderService _orderService;

        public OrdersController(IOrderService orderService)
        {
            _orderService = orderService;
        }

        [Authorize(Roles = "Customer,Vendor,Admin")]
        public async Task<IActionResult> MyOrders()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var orders = await _orderService.GetPlacedOrdersAsync(userId);
            return View(orders);
        }

        [Authorize(Roles = "Vendor,Admin")]
        public async Task<IActionResult> Incoming()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var result = await _orderService.GetIncomingOrdersAsync(userId, User.IsInRole("Admin"));
            if (result.VendorHasNoStall)
            {
                ViewData["VendorHasNoStall"] = true;
            }

            return View(result.Orders);
        }

        public async Task<IActionResult> Details(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var result = await _orderService.GetOrderDetailsAsync(
                id,
                userId,
                User.IsInRole("Admin"),
                User.IsInRole("Vendor"));

            return result.Status switch
            {
                OrderAccessStatus.NotFound => NotFound(),
                OrderAccessStatus.Forbidden => Forbid(),
                _ => View(result.Order)
            };
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Vendor,Admin")]
        public async Task<IActionResult> UpdateStatus(int id, string status, string? returnUrl = null)
        {
            var result = await _orderService.UpdateOrderStatusAsync(
                id,
                status,
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                User.IsInRole("Admin"),
                User.IsInRole("Vendor"));

            switch (result.Outcome)
            {
                case OrderStatusUpdateOutcome.NotFound:
                    return NotFound();
                case OrderStatusUpdateOutcome.Forbidden:
                    return Forbid();
                case OrderStatusUpdateOutcome.InvalidTransition:
                case OrderStatusUpdateOutcome.Failed:
                    TempData["Error"] = result.Message;
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    {
                        return LocalRedirect(returnUrl);
                    }
                    return RedirectToAction(nameof(Incoming));
                default:
                    TempData["Success"] = result.Message;
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    {
                        return LocalRedirect(returnUrl);
                    }
                    return RedirectToAction(nameof(Incoming));
            }
        }
    }
}
