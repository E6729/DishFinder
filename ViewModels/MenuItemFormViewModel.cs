using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace DishFinder.ViewModels
{
    public class MenuItemFormViewModel
    {
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string Name { get; set; } = "";

        [Range(0.01, 100000, ErrorMessage = "Price must be greater than 0.")]
        public decimal Price { get; set; }

        [StringLength(500)]
        public string? Description { get; set; }

        [Display(Name = "Available")]
        public bool IsAvailable { get; set; } = true;

        [Required(ErrorMessage = "Please select a stall.")]
        [Display(Name = "Stall")]
        public int? StallId { get; set; }

        public string? ImageUrl { get; set; }

        [Display(Name = "Menu Item Image")]
        public IFormFile? ImageFile { get; set; }

        [Display(Name = "Remove current image")]
        public bool RemoveImage { get; set; }

        public string? AssignedStallName { get; set; }

        public IEnumerable<SelectListItem> StallOptions { get; set; } = Enumerable.Empty<SelectListItem>();
    }
}
