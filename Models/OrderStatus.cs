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

    private static readonly IReadOnlyDictionary<string, string[]> AllowedTransitions =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [Pending] = new[] { Preparing, Cancelled },
            [Preparing] = new[] { Ready, Cancelled },
            [Ready] = new[] { Completed },
            [Completed] = Array.Empty<string>(),
            [Cancelled] = Array.Empty<string>()
        };

    public static IReadOnlyList<string> GetAllowedNextStatuses(string? currentStatus)
    {
        if (currentStatus != null && AllowedTransitions.TryGetValue(currentStatus, out var next))
        {
            return next;
        }
        return Array.Empty<string>();
    }

    public static bool CanTransition(string? currentStatus, string? nextStatus)
    {
        if (string.IsNullOrEmpty(nextStatus))
        {
            return false;
        }
        return GetAllowedNextStatuses(currentStatus).Contains(nextStatus, StringComparer.Ordinal);
    }
}