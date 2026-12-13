using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Http;

namespace DishFinder.ViewModels
{
    public class MenuItemFormViewModel
    {
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string Name { get; set; } = "";

        [Range(0.01, 100000, ErrorMessage = "Price must be greater than 0.")]
        public decimal Price { get; set; }

        public string? Description { get; set; }

        [Display(Name = "Available")]
        public bool IsAvailable { get; set; } = true;

        [Required(ErrorMessage = "Please select a stall.")]
        [Display(Name = "Stall")]
        public int? StallId { get; set; }

        public IEnumerable<SelectListItem> StallOptions { get; set; } = Enumerable.Empty<SelectListItem>();

        [Range(0, int.MaxValue)]
        [Display(Name = "Stock")]
        public int? Stock { get; set; }

        public string? ImageUrl { get; set; }

        [Display(Name = "Item Image")]
        public IFormFile? ImageFile { get; set; }
    }
}
