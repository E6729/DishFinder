using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Http;

namespace DishFinder.ViewModels
{
    public class StallFormViewModel
    {
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string Name { get; set; } = "";

        public string? Description { get; set; }

        [Required, StringLength(50)]
        public string Location { get; set; } = "";

        [Display(Name = "Cuisine")]
        public int? CuisineId { get; set; }

        [Display(Name = "Merchant Owner")]
        public string? OwnerId { get; set; }

        public IEnumerable<SelectListItem> CuisineOptions { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> OwnerOptions { get; set; } = Enumerable.Empty<SelectListItem>();

        public string? ImageUrl { get; set; }

        [Display(Name = "Item Image")]
        public IFormFile? ImageFile { get; set; }
    }
}
