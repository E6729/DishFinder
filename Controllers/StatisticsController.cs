using System.Security.Claims;
using DishFinder.Extensions;
using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Controllers
{
    [Authorize(Roles = "Vendor,Admin")]
    public class StatisticsController : Controller
    {
        private readonly DishFinderDbContext _context;

        public StatisticsController(DishFinderDbContext context)
        {
            _context = context;
        }

        // GET: /Statistics?period=day|week|month&from=2026-12-01&to=2026-12-31&menuItemId=3
        public async Task<IActionResult> Index(string? period, DateTime? from, DateTime? to, int? menuItemId)
        {
            var p = period switch { "week" => "week", "month" => "month", _ => "day" };

            // Work out the date range (all dates are Manila calendar dates) ----
            var today = DateTime.UtcNow.ToManilaTime().Date;
            var defaultDays = p switch { "week" => 83, "month" => 364, _ => 29 };

            var toDate = (to ?? today).Date;
            var fromDate = (from ?? toDate.AddDays(-defaultDays)).Date;
            if (fromDate > toDate) (fromDate, toDate) = (toDate, fromDate);
            if ((toDate - fromDate).TotalDays > 730) fromDate = toDate.AddDays(-730);

            // Widen the range to whole buckets so the first/last week or month is complete
            var rangeStart = BucketStart(fromDate, p);
            var rangeEnd = NextBucket(BucketStart(toDate, p), p).AddDays(-1);

            // Orders are stored in UTC. Manila is UTC+8.
            var fromUtc = rangeStart.AddHours(-8);
            var toUtcExclusive = rangeEnd.AddDays(1).AddHours(-8);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var isAdmin = User.IsInRole("Admin");

            // ---- 2. The menu items this user is allowed to see ----
            var foodsQuery = _context.MenuItems.AsNoTracking().Where(m => m.Stall != null);
            if (!isAdmin)
            {
                foodsQuery = foodsQuery.Where(m => m.Stall!.OwnerId == userId);
            }

            var foods = await foodsQuery
                .OrderBy(m => m.Name)
                .Select(m => new { m.Id, m.Name, StallName = m.Stall!.Name, m.IsAvailable, m.Stock })
                .ToListAsync();

            // Ignore a menu item filter that isn't one of theirs
            if (menuItemId.HasValue && !foods.Any(f => f.Id == menuItemId.Value))
            {
                menuItemId = null;
            }

            // ---- 3. The sales rows (cancelled orders don't count) ----
            var query = _context.OrderItems.AsNoTracking()
                .Where(i => i.Order!.Status != OrderStatus.Cancelled
                         && i.Order.OrderDate >= fromUtc
                         && i.Order.OrderDate < toUtcExclusive);

            if (!isAdmin)
            {
                query = query.Where(i => i.Order!.Stall!.OwnerId == userId);
            }

            if (menuItemId.HasValue)
            {
                query = query.Where(i => i.MenuItemId == menuItemId.Value);
            }

            var rows = await query
                .Select(i => new
                {
                    OrderDate = i.Order!.OrderDate,
                    i.MenuItemId,
                    i.Quantity,
                    i.UnitPrice
                })
                .ToListAsync();

            // Convert to Manila dates in memory (SQL can't call our helper)
            var sales = rows.Select(r => new
            {
                Day = r.OrderDate.ToManilaTime().Date,
                r.MenuItemId,
                r.Quantity,
                Revenue = r.UnitPrice * r.Quantity
            }).ToList();

            // ---- 4. Chart data: one point per day/week/month, zeros for empty buckets ----
            var byBucket = sales
                .GroupBy(s => BucketStart(s.Day, p))
                .ToDictionary(g => g.Key, g => (Units: g.Sum(x => x.Quantity), Revenue: g.Sum(x => x.Revenue)));

            var labels = new List<string>();
            var units = new List<int>();
            var revenue = new List<decimal>();

            for (var b = rangeStart; b <= rangeEnd; b = NextBucket(b, p))
            {
                byBucket.TryGetValue(b, out var totals);   // (0, 0) when nothing was sold
                labels.Add(BucketLabel(b, p));
                units.Add(totals.Units);
                revenue.Add(totals.Revenue);
            }

            // ---- 5. Per-menu-item table (includes items with zero sales) ----
            var byFood = sales
                .Where(s => s.MenuItemId.HasValue)
                .GroupBy(s => s.MenuItemId!.Value)
                .ToDictionary(g => g.Key, g => (Units: g.Sum(x => x.Quantity), Revenue: g.Sum(x => x.Revenue)));

            var foodRows = foods
                .Where(f => !menuItemId.HasValue || f.Id == menuItemId.Value)
                .Select(f =>
                {
                    byFood.TryGetValue(f.Id, out var totals);
                    return new FoodStatRow
                    {
                        MenuItemId = f.Id,
                        Name = f.Name,
                        StallName = f.StallName,
                        IsAvailable = f.IsAvailable,
                        Stock = f.Stock,
                        UnitsSold = totals.Units,
                        Revenue = totals.Revenue
                    };
                })
                .OrderByDescending(r => r.Revenue)
                .ThenBy(r => r.Name)
                .ToList();

            var model = new StatisticsViewModel
            {
                Period = p,
                From = fromDate,
                To = toDate,
                MenuItemId = menuItemId,
                FoodOptions = foods.Select(f => new SelectListItem
                {
                    Value = f.Id.ToString(),
                    Text = $"{f.Name} ({f.StallName})",
                    Selected = f.Id == menuItemId
                }).ToList(),
                TotalUnits = sales.Sum(s => s.Quantity),
                TotalRevenue = sales.Sum(s => s.Revenue),
                ChartLabels = labels,
                ChartUnits = units,
                ChartRevenue = revenue,
                Foods = foodRows
            };

            return View(model);
        }

        // ---- helpers ----

        private static DateTime BucketStart(DateTime d, string period)
        {
            d = d.Date;
            return period switch
            {
                "week" => d.AddDays(-(((int)d.DayOfWeek + 6) % 7)),   // Monday of that week
                "month" => new DateTime(d.Year, d.Month, 1),
                _ => d
            };
        }

        private static DateTime NextBucket(DateTime start, string period) => period switch
        {
            "week" => start.AddDays(7),
            "month" => start.AddMonths(1),
            _ => start.AddDays(1)
        };

        private static string BucketLabel(DateTime start, string period) => period switch
        {
            "week" => "Week of " + start.ToString("MMM d"),
            "month" => start.ToString("MMM yyyy"),
            _ => start.ToString("MMM d")
        };
    }
}
