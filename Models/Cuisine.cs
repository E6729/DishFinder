using System.ComponentModel.DataAnnotations;

namespace DishFinder.Models
{
    public class Cuisine
    {
        public int Id { get; set; }

        [Required, StringLength(50)]
        public string Name { get; set; } = "";

        public List<Stall> Stalls { get; set; } = new();
    }
}

