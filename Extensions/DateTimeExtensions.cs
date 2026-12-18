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

    public static string ToRelativeTimeString(this DateTime dateTime)
    {
        var utc = dateTime.Kind switch
        {
            DateTimeKind.Utc => dateTime,
            DateTimeKind.Local => dateTime.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
        };

        var elapsed = DateTime.UtcNow - utc;
        if (elapsed.TotalSeconds < 60) return "just now";

        var minutes = (int)elapsed.TotalMinutes;
        if (minutes < 60) return minutes == 1 ? "1 minute ago" : $"{minutes} minutes ago";

        var hours = (int)elapsed.TotalHours;
        if (hours < 24) return hours == 1 ? "1 hour ago" : $"{hours} hours ago";

        var days = (int)elapsed.TotalDays;
        if (days == 1) return "yesterday";
        if (days < 7) return $"{days} days ago";

        var weeks = days / 7;
        if (days < 30) return weeks == 1 ? "1 week ago" : $"{weeks} weeks ago";

        var months = days / 30;
        if (days < 365) return months == 1 ? "1 month ago" : $"{months} months ago";

        var years = days / 365;
        return years == 1 ? "1 year ago" : $"{years} years ago";
    }
}
