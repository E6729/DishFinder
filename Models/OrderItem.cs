using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DishFinder.Models
{
    public class OrderItem
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int? MenuItemId { get; set; }
        public MenuItem? MenuItem { get; set; }

        [Range (1, 100)]
        public int Quantity { get; set; }
        public string ItemName { get; set; } = "";

        [Column(TypeName = "decimal(10,2)")]
        public decimal UnitPrice { get; set; }
    }
}
