using DishFinder.Data;
using DishFinder.Models;
using DishFinder.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace DishFinder.Controllers
{
    [Authorize(Roles = "Admin")]
    public class UsersController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly DishFinderDbContext _context;

        public UsersController(UserManager<ApplicationUser> userManager, DishFinderDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var users = await _userManager.Users
                .AsNoTracking()
                .OrderBy(u => u.Email)
                .ToListAsync();

            var model = new List<UserListItemViewModel>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                model.Add(new UserListItemViewModel
                {
                    Id = user.Id,
                    FullName = user.FullName,
                    Email = user.Email ?? user.UserName ?? "",
                    Roles = roles
                });
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PromoteToVendor(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == currentUserId)
            {
                TempData["Error"] = "You cannot change your own role.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            if (await _userManager.IsInRoleAsync(user, "Admin"))
            {
                var admins = await _userManager.GetUsersInRoleAsync("Admin");
                TempData["Error"] = admins.Count <= 1
                    ? "Cannot remove or change the last Admin."
                    : "Admin roles cannot be changed here.";
                return RedirectToAction(nameof(Index));
            }

            if (await _userManager.IsInRoleAsync(user, "Vendor"))
            {
                return RedirectToAction(nameof(Index));
            }

            var addResult = await _userManager.AddToRoleAsync(user, "Vendor");
            if (addResult.Succeeded)
            {
                if (await _userManager.IsInRoleAsync(user, "Customer"))
                {
                    await _userManager.RemoveFromRoleAsync(user, "Customer");
                }
                await _userManager.UpdateSecurityStampAsync(user);
                TempData["Success"] = $"{user.Email} has been promoted to Merchant.";
            }
            else
            {
                TempData["Error"] = "Unable to promote user to Merchant.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DemoteToCustomer(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == currentUserId)
            {
                TempData["Error"] = "You cannot change your own role.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            if (await _userManager.IsInRoleAsync(user, "Admin"))
            {
                var admins = await _userManager.GetUsersInRoleAsync("Admin");
                TempData["Error"] = admins.Count <= 1
                    ? "Cannot remove or change the last Admin."
                    : "Admin roles cannot be changed here.";
                return RedirectToAction(nameof(Index));
            }

            if (!await _userManager.IsInRoleAsync(user, "Vendor"))
            {
                return RedirectToAction(nameof(Index));
            }

            var ownedStalls = await _context.Stalls
                .Where(s => s.OwnerId == user.Id)
                .ToListAsync();
            foreach (var stall in ownedStalls)
            {
                stall.OwnerId = null;
            }
            await _context.SaveChangesAsync();

            var removeResult = await _userManager.RemoveFromRoleAsync(user, "Vendor");
            if (removeResult.Succeeded)
            {
                if (!await _userManager.IsInRoleAsync(user, "Customer"))
                {
                    await _userManager.AddToRoleAsync(user, "Customer");
                }
                await _userManager.UpdateSecurityStampAsync(user);
                TempData["Success"] = $"{user.Email} has been demoted to Customer and unassigned from their stall(s).";
            }
            else
            {
                TempData["Error"] = "Unable to demote user to Customer.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
