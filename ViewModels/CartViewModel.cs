namespace DishFinder.ViewModels
{
    public class CartViewModel
    {
        public List<CartStallGroupViewModel> StallGroups { get; set; } = new();
        public string CheckoutToken { get; set; } = "";

        public int TotalItems => StallGroups.Sum(g => g.Items.Sum(i => i.Quantity));
        public decimal TotalAmount => StallGroups.Sum(g => g.Subtotal);
        public bool IsEmpty => StallGroups.Count == 0;
    }

    public class CartStallGroupViewModel
    {
        public int StallId { get; set; }
        public string StallName { get; set; } = "";
        public string? StallNumber { get; set; }
        public string? Location { get; set; }
        public List<CartLineViewModel> Items { get; set; } = new();

        public decimal Subtotal => Items.Sum(i => i.Subtotal);
    }

    public class CartLineViewModel
    {
        public int MenuItemId { get; set; }
        public string Name { get; set; } = "";
        public string? ImageUrl { get; set; }
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }

        public decimal Subtotal => UnitPrice * Quantity;
    }
}
