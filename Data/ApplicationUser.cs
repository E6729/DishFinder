using Microsoft.AspNetCore.Identity;

namespace DishFinder.Data;

// Add profile data for application users by adding properties to the ApplicationUser class
public class ApplicationUser : IdentityUser
{
    public string FirstName { get; set; } = "";
    public string? MiddleName { get; set; } = "";
    public string LastName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;


    // Computed, never stored. A property with no setter isn't mapped to a column.
    public string FullName =>
        string.Join(" ", new[] { FirstName, MiddleName, LastName }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
}