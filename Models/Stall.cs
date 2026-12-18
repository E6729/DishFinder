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
        public List<Cuisine> SubTags { get; set; } = new();

        public List<MenuItem> MenuItems { get; set; } = new();

        public List<Review> Reviews { get; set; } = new();

        public string? OwnerId { get; set; }

        public bool IsActive { get; set; } = true;

        // Matches the ImageUrl naming on the picture-property branch
        [StringLength(500)]
        public string? ImageUrl { get; set; }

        public TimeOnly? OpeningTime { get; set; }
        public TimeOnly? ClosingTime { get; set; }

        // Comma-separated canonical short day names, e.g. "Mon,Tue,Wed,Thu,Fri"
        [StringLength(50)]
        public string? OperatingDays { get; set; }
    }
}
    