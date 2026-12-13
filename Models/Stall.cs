using System.ComponentModel.DataAnnotations;

namespace DishFinder.Models
{
    public class Stall
    {
        public int Id { get; set; }
        [Required, StringLength(100)]
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        [StringLength(10)]
        public string? StallNumber { get; set; }
        [StringLength(50)]
        public string? Location { get; set; }

        public int? CuisineId { get; set; }
        public Cuisine? Cuisine { get; set; }

        public List<MenuItem> MenuItems { get; set; } = new();

        public string? OwnerId { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
    