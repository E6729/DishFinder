using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace DishFinder.ViewModels
{
    public class StallFormViewModel
    {
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string Name { get; set; } = "";

        [StringLength(500)]
        public string? Description { get; set; }

        [StringLength(10)]
        [Display(Name = "Stall Number")]
        public string? StallNumber { get; set; }

        [StringLength(50)]
        public string? Location { get; set; }

        [Display(Name = "Cuisine")]
        public int? CuisineId { get; set; }

        [Display(Name = "Merchant Owner")]
        public string? OwnerId { get; set; }

        public IEnumerable<SelectListItem> LocationOptions { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> CuisineOptions { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> OwnerOptions { get; set; } = Enumerable.Empty<SelectListItem>();
    }
}
