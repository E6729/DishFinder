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

        public IActionResult Index()
        {
            return RedirectToAction("Index", "Admin", new { tab = "users" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PromoteToVendor(string userId, string? returnUrl = null)
        {
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _userManagementService.PromoteToVendorAsync(userId, currentUserId);
            return HandleRoleChangeResult(result, returnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DemoteToCustomer(string userId, string? returnUrl = null)
        {
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var result = await _userManagementService.DemoteToCustomerAsync(userId, currentUserId);
            return HandleRoleChangeResult(result, returnUrl);
        }

        private IActionResult HandleRoleChangeResult(UserRoleChangeResult result, string? returnUrl)
        {
            switch (result.Outcome)
            {
                case UserRoleChangeOutcome.NotFound:
                    return NotFound();
                case UserRoleChangeOutcome.Failed:
                    TempData["Error"] = result.Message;
                    break;
                case UserRoleChangeOutcome.Succeeded:
                    TempData["Success"] = result.Message;
                    break;
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction("Index", "Admin", new { tab = "users" });
        }
    }
}
