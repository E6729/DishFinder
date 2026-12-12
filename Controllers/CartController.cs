using DishFinder.Data;
using DishFinder.Extensions;
using DishFinder.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Linq;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CartController : Controller
    {
        private readonly DishFinderDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public CartController(DishFinderDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private List<CartItem> GetCart()
        {
            var json = HttpContext.Session.GetString("Cart");
            //if json is null, return a new empty list
            if(json == null)
            {
                return new List<CartItem>();
            }
            else
            {
                return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
            }
            //otherwise turn the JSON back into a List<CartItem>
        }

        private void SaveCart(List<CartItem> cart)
        {
            //turn the list into a JSON string (JsonSerializer.Serialize)
            var json = JsonSerializer.Serialize(cart);
            //and store it with HttpContext.Session.SetString("Cart", ...)
            HttpContext.Session.SetString("Cart", json);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int MenuItemId)
        {
            // 1. Find the dish in the database (same as how StallsController.Details does it)
            var item = await _context.MenuItems
                .Include(m => m.Stall)
                .FirstOrDefaultAsync(m => m.Id == MenuItemId);
            //    What happens if it's not found?
            if (item == null || item.Stall == null || !item.Stall.IsActive)
            {
                return NotFound();
            }
            // 2. Get the cart
            var cart = GetCart();
            // 3. Is this dish already in the cart?
            var ExistingItem = cart.FirstOrDefault(c => c.MenuItemId == MenuItemId);
            if(ExistingItem != null)
            {
                ExistingItem.Quantity++;
            }
            else
            {
                cart.Add(new CartItem
                {
                    MenuItemId = item.Id,
                    Name = item.Name,
                    Price = item.Price,
                    Quantity = 1
                });

            }
            //    yes -> increase its Quantity
            //    no  -> add a new CartItem built from the dish
            // 4. Save the cart
            SaveCart(cart);
            // 5. Redirect to the cart's Index action
            return RedirectToAction(nameof(Cart));
        }

        public IActionResult Cart()
        {
            // we'll do this after Add works; for now it can
            return View(GetCart());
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
        public async Task<IActionResult> Checkout()
        {
            var cart = GetCart();
            if (!cart.Any()) return RedirectToAction(nameof(Cart));

            var user = await _userManager.GetUserAsync(User);

            // TODO 1: load the real dishes: _context.MenuItems.Where(m => ids.Contains(m.Id)).ToListAsync()
            //         (ids = the MenuItemIds in the cart). The cart's stored prices can be stale, so
            //         use the database values.
            var ids = cart.Select(c => c.MenuItemId).ToList();
            var dishes = await _context.MenuItems
                .Include(m => m.Stall)
                .Where(m => ids.Contains(m.Id))
                .ToListAsync();

            // TODO 2: if any dish is missing or !IsAvailable, don't place anything; go back to the
            //         cart with a message (TempData is useful for this)
            if (dishes.Count != ids.Count || dishes.Any(d => !d.IsAvailable || d.Stall == null || !d.Stall.IsActive))
            {
                TempData["Error"] = "One or more items in your cart are no longer available.";
                return RedirectToAction(nameof(Cart));
            }

            // TODO 3: var checkoutId = Guid.NewGuid();
            var checkoutId = Guid.NewGuid();
            // TODO 4: group the cart lines by their dish's StallId. For each group, create an Order:
            //         CheckoutId, CustomerId (user.Id), CustomerName (user.FullName),
            //         CustomerPhone (user.PhoneNumber), StallId, Status = Pending, OrderDate
            //         and for each line an OrderItem: MenuItemId, Quantity, ItemName and UnitPrice
            //         copied from the database dish
            var dishById = dishes.ToDictionary(d => d.Id);
            var orders = cart
                .GroupBy(line => dishById[line.MenuItemId].StallId)
                .Select(group => new Order
                {
                    CheckoutId = checkoutId,
                    CustomerId = user!.Id,
                    CustomerName = user.FullName,
                    CustomerPhone = user.PhoneNumber ?? "",
                    StallId = (int)group.Key,
                    Status = "Pending", 
                    OrderDate = DateTime.Now,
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

            // TODO 5: _context.Orders.AddRange(...), then ONE await _context.SaveChangesAsync()
            //         (a single SaveChanges is one transaction: all orders save or none do)
            _context.Orders.AddRange(orders);
            await _context.SaveChangesAsync();
            // TODO 6: only after the save succeeds, clear the cart in the session
            SaveCart(new List<CartItem>());
            // TODO 7: redirect to the customer's orders page
            return RedirectToAction("MyOrders","Orders");
        }
    }
}
