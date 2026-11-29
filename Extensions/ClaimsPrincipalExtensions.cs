using System.Security.Claims;

namespace DishFinder.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static bool CanManage(this ClaimsPrincipal user, string? ownerId)
    {
        // TODO: return true if the user is in the "Admin" role
        if (user.IsInRole("Admin"))
        {
            return true;
        }
        // TODO: otherwise return true only if the user is a "Vendor", ownerId is not null,
        //       and ownerId equals user.FindFirstValue(ClaimTypes.NameIdentifier)
        else if (user.IsInRole("Vendor") && ownerId != null && ownerId == user.FindFirstValue(ClaimTypes.NameIdentifier))
        {
            return true;
        }
        else
        {
            return false;
        }
        // TODO: otherwise false
    }
}