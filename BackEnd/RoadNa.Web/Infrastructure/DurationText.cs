namespace RoadNa.Web.Infrastructure;

/// <summary>Lengths of time in short words, the same way on every staff screen: "57 min", "1 h 42 min", "2 days".</summary>
public static class DurationText
{
    /// <summary>A promise in whole hours: "4 hours", "2 days".</summary>
    public static string Hours(int hours) =>
        hours >= 48 && hours % 24 == 0 ? $"{hours / 24} days" : hours == 1 ? "1 hour" : $"{hours} hours";

    /// <summary>A measured length: "57 min", "1 h 42 min", "1 day 4 h", "9 days".</summary>
    public static string Of(TimeSpan span)
    {
        var minutes = (int)Math.Max(1, Math.Abs(span.TotalMinutes));
        if (minutes < 60) return $"{minutes} min";
        if (minutes < 24 * 60) return minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60} min";
        int days = minutes / (24 * 60), hours = minutes / 60 % 24;
        var words = days == 1 ? "1 day" : $"{days} days";
        return hours == 0 || days >= 7 ? words : $"{words} {hours} h";
    }
}
