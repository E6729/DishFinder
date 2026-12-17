using DishFinder.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DishFinder.Controllers
{
    [Authorize(Roles = "Admin")]
    public class UsersController : Controller
    {
        private readonly IUserManagementService _userManagementService;

        public UsersController(IUserManagementService userManagementService)
        {
            _userManagementService = userManagementService;
        }

        public async Task<IActionResult> Index()
        {
            var model = await _userManagementService.GetAllUsersAsync();
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PromoteToVendor(string userId)
        {
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _userManagementService.PromoteToVendorAsync(userId, currentUserId);
            return HandleRoleChangeResult(result);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DemoteToCustomer(string userId)
        {
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _userManagementService.DemoteToCustomerAsync(userId, currentUserId);
            return HandleRoleChangeResult(result);
        }

        private IActionResult HandleRoleChangeResult(UserRoleChangeResult result)
        {
            switch (result.Outcome)
            {
                case UserRoleChangeOutcome.NotFound:
                    return NotFound();
                case UserRoleChangeOutcome.Failed:
                    TempData["Error"] = result.Message;
                    return RedirectToAction(nameof(Index));
                case UserRoleChangeOutcome.Succeeded:
                    TempData["Success"] = result.Message;
                    return RedirectToAction(nameof(Index));
                default:
                    return RedirectToAction(nameof(Index));
            }
        }
    }
}
