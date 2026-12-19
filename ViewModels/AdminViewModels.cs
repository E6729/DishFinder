using DishFinder.Models;

namespace DishFinder.ViewModels;

public class AdminPanelViewModel
{
    public string ActiveTab { get; set; } = "stalls";
    public int StallCount { get; set; }
    public int MenuItemCount { get; set; }
    public int UserCount { get; set; }
    public int OrderCount { get; set; }

    public List<AdminStallRowViewModel> Stalls { get; set; } = new();
    public List<AdminMenuItemRowViewModel> MenuItems { get; set; } = new();
    public List<UserListItemViewModel> Users { get; set; } = new();
    public List<Order> Orders { get; set; } = new();
}

public class AdminStallRowViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? StallNumber { get; set; }
    public string? Location { get; set; }
    public string? CuisineName { get; set; }
    public string? ImageUrl { get; set; }
    public string? OwnerDisplay { get; set; }
    public bool IsActive { get; set; }
    public int MenuItemCount { get; set; }
    public int OrderCount { get; set; }
}

public class AdminMenuItemRowViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public bool IsAvailable { get; set; }
    public string? ImageUrl { get; set; }
    public int StallId { get; set; }
    public string StallName { get; set; } = "";
    public string? StallNumber { get; set; }
    public bool StallIsActive { get; set; }
}
