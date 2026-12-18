namespace DishFinder.ViewModels
{
    public class ManageStallsViewModel
    {
        public List<ManagedStallItemViewModel> Stalls { get; set; } = new();
    }

    public class ManagedStallItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? ImageUrl { get; set; }
        public string? StallNumber { get; set; }
        public string? Location { get; set; }
        public int MenuItemCount { get; set; }
        public int OrderCount { get; set; }
    }
}
