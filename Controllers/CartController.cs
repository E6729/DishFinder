using DishFinder.Data;
using DishFinder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DishFinder.Controllers
{
    [Authorize(Roles = "Customer,Vendor,Admin")]
    public class CartController : Controller
    {
        private readonly ICartService _cartService;
        private readonly UserManager<ApplicationUser> _userManager;

        public CartController(ICartService cartService, UserManager<ApplicationUser> userManager)
        {
            _cartService = cartService;
            _userManager = userManager;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int MenuItemId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _cartService.AddItemAsync(MenuItemId, userId);
            switch (result.Status)
            {
                case CartAddStatus.NotFound:
                    return NotFound();
                case CartAddStatus.SoldOut:
                case CartAddStatus.OwnStallBlocked:
                    TempData["Error"] = result.ErrorMessage;
                    return RedirectToAction("Details", "Stalls", new { id = result.StallId });
                case CartAddStatus.MaxQuantityReached:
                    TempData["Error"] = result.ErrorMessage;
                    return RedirectToAction(nameof(Cart));
                default:
                    return RedirectToAction(nameof(Cart));
            }
        }

        public async Task<IActionResult> Cart()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _cartService.LoadCartAsync(userId);
            if (result.RemovedUnavailableItems && TempData["Error"] == null)
            {
                TempData["Error"] = "Some unavailable menu items were removed from your cart.";
            }

            return View(result.ViewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Decrement(int MenuItemId)
        {
            _cartService.DecrementItem(MenuItemId);
            return RedirectToAction(nameof(Cart));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int? MenuItemId)
        {
            if (MenuItemId == null)
            {
                return NotFound();
            }

            _cartService.RemoveItem(MenuItemId.Value);
            return RedirectToAction(nameof(Cart));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(string? checkoutToken)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            var result = await _cartService.CheckoutAsync(checkoutToken, user);
            switch (result.Status)
            {
                case CartCheckoutStatus.Failed:
                    TempData["Error"] = result.Message;
                    return RedirectToAction(nameof(Cart));
                case CartCheckoutStatus.AlreadySubmitted:
                    return RedirectToAction("MyOrders", "Orders");
                default:
                    TempData["Success"] = result.Message;
                    return RedirectToAction("MyOrders", "Orders");
            }
        }
    }
}
