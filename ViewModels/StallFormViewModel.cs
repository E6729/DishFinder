using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace DishFinder.ViewModels
{
    public class StallFormViewModel
    {
        public const int MaxSubTags = 4;
        public static readonly string[] AllDays = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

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

        [Display(Name = "Main Category")]
        public int? CuisineId { get; set; }

        [Display(Name = "Sub Categories")]
        public List<int> SelectedSubTagIds { get; set; } = new();

        [Display(Name = "Merchant Owner")]
        public string? OwnerId { get; set; }

        public string? ImageUrl { get; set; }

        [Display(Name = "Stall Image")]
        public IFormFile? ImageFile { get; set; }

        [Display(Name = "Remove current image")]
        public bool RemoveImage { get; set; }

        [Display(Name = "Opening Time")]
        [DataType(DataType.Time)]
        public TimeOnly? OpeningTime { get; set; }

        [Display(Name = "Closing Time")]
        [DataType(DataType.Time)]
        public TimeOnly? ClosingTime { get; set; }

        [Display(Name = "Operating Days")]
        public List<string> SelectedDays { get; set; } = new();

        public IEnumerable<SelectListItem> LocationOptions { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> CuisineOptions { get; set; } = Enumerable.Empty<SelectListItem>();
        public IEnumerable<SelectListItem> OwnerOptions { get; set; } = Enumerable.Empty<SelectListItem>();
    }
}
