namespace DishFinder.Extensions;

public static class DateTimeExtensions
{
    private static readonly TimeZoneInfo ManilaTimeZone = ResolveManilaTimeZone();

    private static TimeZoneInfo ResolveManilaTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Manila");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Singapore Standard Time");
        }
    }

    public static DateTime ToManilaTime(this DateTime dateTime)
    {
        var utc = dateTime.Kind switch
        {
            DateTimeKind.Utc => dateTime,
            DateTimeKind.Local => dateTime.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
        };
        return TimeZoneInfo.ConvertTimeFromUtc(utc, ManilaTimeZone);
    }

    public static string ToManilaTimeString(this DateTime dateTime, string format = "MMM d, yyyy h:mm tt")
    {
        return dateTime.ToManilaTime().ToString(format);
    }
}
