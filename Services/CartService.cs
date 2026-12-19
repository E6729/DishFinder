using System.Collections.Concurrent;
using System.Text.Json;
using DishFinder.Data;
using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Services;

/// <summary>
/// Session-backed cart and multi-stall checkout service.
/// </summary>
public class CartService : ICartService
{
    private const string CartSessionKey = "Cart";
    private const string CheckoutTokenSessionKey = "CheckoutToken";
    private static readonly ConcurrentDictionary<Guid, byte> ActiveCheckouts = new();

    private readonly DishFinderDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CartService(DishFinderDbContext context, IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
    }

    private ISession Session => _httpContextAccessor.HttpContext?.Session
        ?? throw new InvalidOperationException("HTTP session is not available.");

    private List<CartItem> GetCart()
    {
        var json = Session.GetString(CartSessionKey);
        if (json == null)
        {
            return new List<CartItem>();
        }

        return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
    }

    private void SaveCart(List<CartItem> cart)
    {
        var json = JsonSerializer.Serialize(cart);
        Session.SetString(CartSessionKey, json);
    }

    public int GetCartItemCount()
    {
        var session = _httpContextAccessor.HttpContext?.Features.Get<ISessionFeature>()?.Session;
        if (session == null) return 0;

        var json = session.GetString(CartSessionKey);
        if (string.IsNullOrEmpty(json)) return 0;

        var cart = JsonSerializer.Deserialize<List<CartItem>>(json);
        return cart?.Sum(i => i.Quantity) ?? 0;
    }

    public async Task<CartAddResult> AddItemAsync(int menuItemId, string? userId)
    {
        var item = await _context.MenuItems
            .Include(m => m.Stall)
            .FirstOrDefaultAsync(m => m.Id == menuItemId);

        if (item == null || item.Stall == null || !item.Stall.IsActive)
        {
            return new CartAddResult(CartAddStatus.NotFound);
        }

        // Merchants cannot order from their own stall
        if (!string.IsNullOrEmpty(userId) && item.Stall.OwnerId == userId)
        {
            return new CartAddResult(
                CartAddStatus.OwnStallBlocked,
                StallId: item.StallId,
                ErrorMessage: "You cannot order from your own stall.");
        }

        if (!item.IsAvailable)
        {
            return new CartAddResult(
                CartAddStatus.SoldOut,
                StallId: item.StallId,
                ErrorMessage: $"\"{item.Name}\" is currently sold out.");
        }

        var cart = GetCart();
        var existingItem = cart.FirstOrDefault(c => c.MenuItemId == menuItemId);
        if (existingItem != null)
        {
            if (existingItem.Quantity >= 100)
            {
                return new CartAddResult(
                    CartAddStatus.MaxQuantityReached,
                    ErrorMessage: "Maximum quantity per menu item is 100.");
            }
            existingItem.Quantity++;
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

        SaveCart(cart);
        return new CartAddResult(CartAddStatus.Added);
    }

    public async Task<CartLoadResult> LoadCartAsync(string? userId)
    {
        var cart = GetCart();
        var removedAny = false;
        var stallGroups = new List<CartStallGroupViewModel>();
        var groupByStallId = new Dictionary<int, CartStallGroupViewModel>();

        if (cart.Any())
        {
            var ids = cart.Select(c => c.MenuItemId).Distinct().ToList();
            var dishes = await _context.MenuItems
                .AsNoTracking()
                .Include(m => m.Stall)
                .Where(m => ids.Contains(m.Id))
                .ToDictionaryAsync(m => m.Id);

            var refreshed = new List<CartItem>();
            var changed = false;

            // Preserve the exact first-added order (oldest -> newest) for both stalls and items
            foreach (var line in cart)
            {
                if (!dishes.TryGetValue(line.MenuItemId, out var dish)
                    || !dish.IsAvailable
                    || !dish.StallId.HasValue
                    || dish.Stall == null
                    || !dish.Stall.IsActive
                    || (!string.IsNullOrEmpty(userId) && dish.Stall.OwnerId == userId))
                {
                    removedAny = true;
                    changed = true;
                    continue;
                }

                var clampedQty = Math.Clamp(line.Quantity, 1, 100);
                if (line.Name != dish.Name || line.Price != dish.Price || line.Quantity != clampedQty)
                {
                    changed = true;
                }

                refreshed.Add(new CartItem
                {
                    MenuItemId = dish.Id,
                    Name = dish.Name,
                    Price = dish.Price,
                    Quantity = clampedQty
                });

                var stallId = dish.StallId.Value;
                if (!groupByStallId.TryGetValue(stallId, out var group))
                {
                    group = new CartStallGroupViewModel
                    {
                        StallId = stallId,
                        StallName = dish.Stall.Name,
                        StallNumber = dish.Stall.StallNumber,
                        Location = dish.Stall.Location
                    };
                    groupByStallId[stallId] = group;
                    stallGroups.Add(group);
                }

                group.Items.Add(new CartLineViewModel
                {
                    MenuItemId = dish.Id,
                    Name = dish.Name,
                    ImageUrl = dish.ImageUrl,
                    UnitPrice = dish.Price,
                    Quantity = clampedQty
                });
            }

            if (changed)
            {
                SaveCart(refreshed);
            }
        }

        var token = Session.GetString(CheckoutTokenSessionKey);
        if (string.IsNullOrEmpty(token))
        {
            token = Guid.NewGuid().ToString("N");
            Session.SetString(CheckoutTokenSessionKey, token);
        }

        var viewModel = new CartViewModel
        {
            StallGroups = stallGroups,
            CheckoutToken = token
        };

        return new CartLoadResult(viewModel, removedAny);
    }

    public void DecrementItem(int menuItemId)
    {
        var cart = GetCart();
        var item = cart.FirstOrDefault(c => c.MenuItemId == menuItemId);
        if (item == null)
        {
            return;
        }

        if (item.Quantity > 1)
        {
            item.Quantity--;
        }
        else
        {
            cart.Remove(item);
        }

        SaveCart(cart);
    }

    public void RemoveItem(int menuItemId)
    {
        var cart = GetCart();
        var itemToRemove = cart.FirstOrDefault(c => c.MenuItemId == menuItemId);
        if (itemToRemove != null)
        {
            cart.Remove(itemToRemove);
            SaveCart(cart);
        }
    }

    public async Task<CartCheckoutResult> CheckoutAsync(string? checkoutToken, ApplicationUser user)
    {
        var cart = GetCart();
        if (!cart.Any())
        {
            return new CartCheckoutResult(CartCheckoutStatus.Failed, "Your cart is empty.");
        }

        var sessionToken = Session.GetString(CheckoutTokenSessionKey);
        if (string.IsNullOrEmpty(checkoutToken)
            || !string.Equals(checkoutToken, sessionToken, StringComparison.Ordinal)
            || !Guid.TryParse(checkoutToken, out var checkoutId))
        {
            return new CartCheckoutResult(
                CartCheckoutStatus.Failed,
                "Your checkout session expired or was already submitted. Please review your cart.");
        }

        // Guard against concurrent double-submits of the same checkout token
        if (!ActiveCheckouts.TryAdd(checkoutId, 0))
        {
            return new CartCheckoutResult(CartCheckoutStatus.AlreadySubmitted);
        }

        try
        {
            if (await _context.Orders.AsNoTracking().AnyAsync(o => o.CheckoutId == checkoutId))
            {
                SaveCart(new List<CartItem>());
                Session.Remove(CheckoutTokenSessionKey);
                return new CartCheckoutResult(CartCheckoutStatus.AlreadySubmitted);
            }

            if (cart.Any(c => c.Quantity < 1 || c.Quantity > 100))
            {
                return new CartCheckoutResult(
                    CartCheckoutStatus.Failed,
                    "Each menu item quantity must be between 1 and 100.");
            }

            var ids = cart.Select(c => c.MenuItemId).Distinct().ToList();
            var dishes = await _context.MenuItems
                .AsNoTracking()
                .Include(m => m.Stall)
                .Where(m => ids.Contains(m.Id))
                .ToListAsync();

            if (dishes.Count != ids.Count || dishes.Any(d => !d.IsAvailable || !d.StallId.HasValue || d.Stall == null || !d.Stall.IsActive))
            {
                return new CartCheckoutResult(
                    CartCheckoutStatus.Failed,
                    "One or more menu items in your cart are no longer available.");
            }

            if (dishes.Any(d => d.Stall!.OwnerId == user.Id))
            {
                return new CartCheckoutResult(
                    CartCheckoutStatus.Failed,
                    "You cannot order from your own stall. Please review your cart.");
            }

            var dishById = dishes.ToDictionary(d => d.Id);
            var groupedCart = cart
                .GroupBy(line => dishById[line.MenuItemId].StallId!.Value)
                .ToList();
            var orderCodes = await GenerateUniqueOrderCodesAsync(groupedCart.Count);

            var orders = groupedCart
                .Select((group, index) => new Order
                {
                    OrderCode = orderCodes[index],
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

            _context.Orders.AddRange(orders);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return new CartCheckoutResult(
                    CartCheckoutStatus.Failed,
                    "Unable to place your order because a selected item or stall may have changed. Please review your cart.");
            }

            SaveCart(new List<CartItem>());
            Session.Remove(CheckoutTokenSessionKey);
            return new CartCheckoutResult(CartCheckoutStatus.Succeeded, "Your order has been placed.");
        }
        finally
        {
            ActiveCheckouts.TryRemove(checkoutId, out _);
        }
    }

    private async Task<List<string>> GenerateUniqueOrderCodesAsync(int count)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        var codes = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            string? selected = null;
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var candidate = Order.GenerateCode();
                if (!used.Contains(candidate)
                    && !await _context.Orders.AsNoTracking().AnyAsync(o => o.OrderCode == candidate))
                {
                    selected = candidate;
                    break;
                }
            }

            if (selected == null)
            {
                throw new InvalidOperationException("Unable to generate a unique order code.");
            }

            used.Add(selected);
            codes.Add(selected);
        }

        return codes;
    }
}
