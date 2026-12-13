using DishFinder.Data;
using DishFinder.Models;
using Microsoft.EntityFrameworkCore;

namespace DishFinder.Services
{
    public class StockService
    {
        private readonly DishFinderDbContext _context;
        public StockService(DishFinderDbContext context) => _context = context;

        // Atomic: the UPDATE only fires if Stock is still >= quantity at execution time,
        // so two customers can't both take the last portion.
        public async Task<bool> TryDecrementAsync(int menuItemId, int quantity)
        {
            if (quantity <= 0) return false;

            var item = await _context.MenuItems.AsNoTracking()
                .Where(m => m.Id == menuItemId)
                .Select(m => new { m.Stock, m.IsAvailable })
                .FirstOrDefaultAsync();

            if (item == null || !item.IsAvailable) return false;
            if (item.Stock == null) return true;          // untracked = unlimited
            if (item.Stock < quantity) return false;      // friendly early exit

            var affected = await _context.MenuItems
                .Where(m => m.Id == menuItemId && m.Stock != null && m.Stock >= quantity)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.Stock, m => m.Stock - quantity));

            if (affected != 1) return false;              // someone else took it

            await _context.MenuItems
                .Where(m => m.Id == menuItemId && m.Stock != null && m.Stock <= 0)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsAvailable, false));

            return true;
        }

        // Gives stock back on cancellation. Skips untracked items.
        public async Task RestoreAsync(int menuItemId, int quantity)
        {
            if (quantity <= 0) return;

            await _context.MenuItems
                .Where(m => m.Id == menuItemId && m.Stock != null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.Stock, m => m.Stock + quantity)
                    .SetProperty(m => m.IsAvailable, true));
        }
    }
}