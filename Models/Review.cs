using System.ComponentModel.DataAnnotations;

namespace DishFinder.Models
{
    public class Review
    {
        public int Id { get; set; }

        public int StallId { get; set; }
        public Stall? Stall { get; set; }

        public int? MenuItemId { get; set; }
        public MenuItem? MenuItem { get; set; }

        [Range(1, 5)]
        public int Rating { get; set; }

        [StringLength(500)]
        public string? Comment { get; set; }

        [StringLength(450)]
        public string? UserId { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}

