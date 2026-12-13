using DishFinder.Data;
using DishFinder.Extensions;
using DishFinder.Models;
using DishFinder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Concurrent;
using System.Linq;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CartController : Controller
    {
        private const string CheckoutTokenSessionKey = "CheckoutToken";
        private static readonly ConcurrentDictionary<Guid, byte> ActiveCheckouts = new();

        private readonly DishFinderDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly StockService _stock;

        public CartController(DishFinderDbContext context, UserManager<ApplicationUser> userManager, StockService stock)
        {
            _context = context;
            _userManager = userManager;
            _stock = stock;
        }

        private List<CartItem> GetCart()
        {
            var json = HttpContext.Session.GetString("Cart");
            if (json == null)
            {
                return new List<CartItem>();
            }
            else
            {
                return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
            }
        }

        private void SaveCart(List<CartItem> cart)
        {
            var json = JsonSerializer.Serialize(cart);
            HttpContext.Session.SetString("Cart", json);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int MenuItemId)
        {
            var item = await _context.MenuItems
                .Include(m => m.Stall)
                .FirstOrDefaultAsync(m => m.Id == MenuItemId);

            if (item == null || item.Stall == null || !item.Stall.IsActive)
            {
                return NotFound();
            }
            if (!item.IsAvailable || (item.Stock is int stockLeft && stockLeft <= 0))
            {
                TempData["Error"] = $"\"{item.Name}\" is currently sold out.";
                return RedirectToAction("Details", "Stalls", new { id = item.StallId });
            }

            var cart = GetCart();
            var ExistingItem = cart.FirstOrDefault(c => c.MenuItemId == MenuItemId);
            if (ExistingItem != null)
            {
                if (ExistingItem.Quantity >= 100)
                {
                    TempData["Error"] = "Maximum quantity per menu item is 100.";
                    return RedirectToAction(nameof(Cart));
                }
                if (item.Stock is int left && ExistingItem.Quantity >= left)
                {
                    TempData["Error"] = $"Only {left} of \"{item.Name}\" available.";
                    return RedirectToAction(nameof(Cart));
                }
                ExistingItem.Quantity++;
            }
            else
            {
                cart.Add(new CartItem
                {
                    MenuItemId = item.Id,
                    Name = item.Name,
                    Price = item.Price,
                    ImageUrl = item.ImageUrl,
                    Quantity = 1
                });
            }

            SaveCart(cart);
            return RedirectToAction(nameof(Cart));
        }

        public async Task<IActionResult> Cart()
        {
            var cart = GetCart();
            if (cart.Any())
            {
                var ids = cart.Select(c => c.MenuItemId).Distinct().ToList();
                var dishes = await _context.MenuItems
                    .AsNoTracking()
                    .Include(m => m.Stall)
                    .Where(m => ids.Contains(m.Id))
                    .ToDictionaryAsync(m => m.Id);

                var refreshed = new List<CartItem>();
                var removedAny = false;
                var changed = false;
                var stockClamped = false;

                foreach (var line in cart)
                {
                    if (!dishes.TryGetValue(line.MenuItemId, out var dish)
                        || !dish.IsAvailable
                        || dish.Stall == null
                        || !dish.Stall.IsActive)
                    {
                        removedAny = true;
                        changed = true;
                        continue;
                    }

                    var clampedQty = Math.Clamp(line.Quantity, 1, 100);

                    if (dish.Stock is int stockLeft)
                    {
                        if (stockLeft <= 0)
                        {
                            removedAny = true;
                            changed = true;
                            continue;
                        }
                        if (clampedQty > stockLeft)
                        {
                            clampedQty = stockLeft;
                            stockClamped = true;
                            changed = true;
                        }
                    }

                    if (line.Name != dish.Name || line.Price != dish.Price || line.ImageUrl != dish.ImageUrl || line.Quantity != clampedQty)
                    {
                        changed = true;
                    }

                    refreshed.Add(new CartItem
                    {
                        MenuItemId = dish.Id,
                        Name = dish.Name,
                        Price = dish.Price,
                        Quantity = clampedQty,
                        ImageUrl = dish.ImageUrl,
                    });
                }

                if (changed)
                {
                    SaveCart(refreshed);
                }

                if (removedAny && TempData["Error"] == null)
                {
                    TempData["Error"] = "Some unavailable menu items were removed from your cart.";
                }
                else if (stockClamped && TempData["Error"] == null)
                {
                    TempData["Error"] = "Some quantities were reduced to the available stock.";
                }

                cart = refreshed;
            }

            var token = HttpContext.Session.GetString(CheckoutTokenSessionKey);
            if (string.IsNullOrEmpty(token))
            {
                token = Guid.NewGuid().ToString("N");
                HttpContext.Session.SetString(CheckoutTokenSessionKey, token);
            }
            ViewData["CheckoutToken"] = token;

            return View(cart);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int? MenuItemId)
        {
            if (MenuItemId == null)
            {
                return NotFound();
            }

            var cart = GetCart();
            var ItemToRemove = cart.FirstOrDefault(c => c.MenuItemId == MenuItemId);
            if (ItemToRemove != null)
            {
                cart.Remove(ItemToRemove);
                SaveCart(cart);
            }

            return RedirectToAction(nameof(Cart));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> Checkout(string? checkoutToken)
        {
            var cart = GetCart();
            if (!cart.Any())
            {
                TempData["Error"] = "Your cart is empty.";
                return RedirectToAction(nameof(Cart));
            }

            var sessionToken = HttpContext.Session.GetString(CheckoutTokenSessionKey);
            if (string.IsNullOrEmpty(checkoutToken)
                || !string.Equals(checkoutToken, sessionToken, StringComparison.Ordinal)
                || !Guid.TryParse(checkoutToken, out var checkoutId))
            {
                TempData["Error"] = "Your checkout session expired or was already submitted. Please review your cart.";
                return RedirectToAction(nameof(Cart));
            }

            if (!ActiveCheckouts.TryAdd(checkoutId, 0))
            {
                return RedirectToAction("MyOrders", "Orders");
            }

            try
            {
                if (await _context.Orders.AsNoTracking().AnyAsync(o => o.CheckoutId == checkoutId))
                {
                    SaveCart(new List<CartItem>());
                    HttpContext.Session.Remove(CheckoutTokenSessionKey);
                    return RedirectToAction("MyOrders", "Orders");
                }

                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return Challenge();
                }

                if (cart.Any(c => c.Quantity < 1 || c.Quantity > 100))
                {
                    TempData["Error"] = "Each menu item quantity must be between 1 and 100.";
                    return RedirectToAction(nameof(Cart));
                }

                var ids = cart.Select(c => c.MenuItemId).Distinct().ToList();
                var dishes = await _context.MenuItems
                    .AsNoTracking()
                    .Include(m => m.Stall)
                    .Where(m => ids.Contains(m.Id))
                    .ToListAsync();

                if (dishes.Count != ids.Count || dishes.Any(d => !d.IsAvailable || !d.StallId.HasValue || d.Stall == null || !d.Stall.IsActive))
                {
                    TempData["Error"] = "One or more menu items in your cart are no longer available.";
                    return RedirectToAction(nameof(Cart));
                }

                var dishById = dishes.ToDictionary(d => d.Id);

                // Friendly pre-check; the authoritative guard is the atomic decrement below.
                foreach (var line in cart)
                {
                    var dish = dishById[line.MenuItemId];
                    if (dish.Stock is int stockLeft && stockLeft < line.Quantity)
                    {
                        TempData["Error"] = $"Only {stockLeft} of \"{dish.Name}\" left in stock.";
                        return RedirectToAction(nameof(Cart));
                    }
                }

                var orders = cart
                    .GroupBy(line => dishById[line.MenuItemId].StallId!.Value)
                    .Select(group => new Order
                    {
                        CheckoutId = checkoutId,
                        CustomerId = user.Id,
                        CustomerName = user.FullName,
                        CustomerPhone = user.PhoneNumber ?? "",
                        StallId = group.Key,
                        Status = OrderStatus.Pending,
                        OrderDate = DateTime.UtcNow,
                        OrderItems = group.Select(line =>
                        {
                            var dish = dishById[line.MenuItemId];
                            return new OrderItem
                            {
                                MenuItemId = dish.Id,
                                Quantity = line.Quantity,
                                ItemName = dish.Name,
                                UnitPrice = dish.Price
                            };
                        }).ToList()
                    })
                    .ToList();

                await using var tx = await _context.Database.BeginTransactionAsync();

                foreach (var line in cart)
                {
                    if (!await _stock.TryDecrementAsync(line.MenuItemId, line.Quantity))
                    {
                        await tx.RollbackAsync();
                        TempData["Error"] = $"Not enough stock for \"{line.Name}\". Nothing was saved; your cart is unchanged.";
                        return RedirectToAction(nameof(Cart));
                    }
                }

                _context.Orders.AddRange(orders);
                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                SaveCart(new List<CartItem>());
                HttpContext.Session.Remove(CheckoutTokenSessionKey);
                TempData["Success"] = "Your order has been placed.";
                return RedirectToAction("MyOrders", "Orders");
            }
            finally
            {
                ActiveCheckouts.TryRemove(checkoutId, out _);
            }
        }
    }
}