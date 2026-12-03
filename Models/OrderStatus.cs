namespace DishFinder.Models;

public static class OrderStatus
{
    public const string Pending = "Pending";
    public const string Preparing = "Preparing";
    public const string Ready = "Ready";
    public const string Cancelled = "Cancelled";
    public const string Completed = "Completed";

    // A list of all valid values, for validation and dropdowns
    public static readonly string[] All = { Pending, Preparing, Ready, Cancelled, Completed };
}