using System.ComponentModel.DataAnnotations;

namespace DishFinder.Models
{
    public class MenuItem
    {
        public int Id { get; set; }

        [Required,StringLength(100)]
        public string Name { get; set; } = "";
        [Range(0.01, 100000, ErrorMessage = "Price must be greater than 0.")]
        public decimal Price { get; set; }
        public string? Description { get; set; }
        public bool IsAvailable { get; set; } = true;

        // Matches the ImageUrl naming on the picture-property branch
        [StringLength(500)]
        public string? ImageUrl { get; set; }

        public int? StallId { get; set; }

        public Stall? Stall { get; set; }
        public List<Review> Reviews { get; set; } = new();
    }
}
