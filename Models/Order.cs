namespace DishFinder.Models
{
    public class Order
    {
        public int Id { get; set; }
        public string? CustomerName { get; set; } = "";
        public DateTime OrderDate { get; set; } = DateTime.UtcNow;
        public string? Status { get; set; } = "Pending";
        public List<OrderItem> OrderItems { get; set; } = new();
        public Guid CheckoutId { get; set; }        // same value for every order from one checkout
        public string? CustomerId { get; set; }     // the user's Identity id
        public string CustomerPhone { get; set; } = "";
        public int StallId { get; set; }            // which stall this order is for
        public Stall? Stall { get; set; }

        // No setter, so EF doesn't make a column for it:
        public decimal Total => OrderItems.Sum(i => i.UnitPrice * i.Quantity);
    }
}
