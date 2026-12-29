using System.Globalization;

namespace RoadNa.Web.Infrastructure;

/// <summary>Times are stored in UTC. People in Jordan read them in local time (UTC+3 all year since 2022): "today, 3:00 pm".</summary>
public static class AmmanTime
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(3);

    /// <summary>The other way round: a time a person typed in a form (Jordan time) becomes the UTC time we store.</summary>
    public static DateTime ToUtc(DateTime local) => DateTime.SpecifyKind(local, DateTimeKind.Unspecified).Subtract(Offset);

    public static DateTime ToLocal(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(Offset);

    /// <summary>The date in Jordan now.</summary>
    public static DateOnly Today(DateTime nowUtc) => DateOnly.FromDateTime(ToLocal(nowUtc));

    /// <summary>Midnight in Jordan of today (or some days back), as UTC: where a local day starts in the database.</summary>
    public static DateTime DayStart(DateTime nowUtc, int daysBack = 0) => ToUtc(ToLocal(nowUtc).Date.AddDays(-daysBack));

    /// <summary>The first moment of a month in Jordan (this month, or some months back), as UTC.</summary>
    public static DateTime MonthStart(DateTime nowUtc, int monthsBack = 0)
    {
        var local = ToLocal(nowUtc);
        return ToUtc(new DateTime(local.Year, local.Month, 1).AddMonths(-monthsBack));
    }

    /// <summary>The first moment of a year in Jordan, as UTC.</summary>
    public static DateTime YearStart(int year) => ToUtc(new DateTime(year, 1, 1));

    /// <summary>The last time the clock in Jordan showed this hour (today, or yesterday when it is still earlier), as UTC.</summary>
    public static DateTime LastAt(int hour, DateTime nowUtc)
    {
        var today = DayStart(nowUtc).AddHours(hour);
        return today <= nowUtc ? today : today.AddDays(-1);
    }

    /// <summary>"Good morning" until noon, Jordan time, then afternoon and evening.</summary>
    public static string Greeting(DateTime nowUtc) => ToLocal(nowUtc).Hour switch { < 12 => "Good morning", < 18 => "Good afternoon", _ => "Good evening" };

    /// <summary>"today, 3:00 pm", "tomorrow, 9:30 am", "yesterday, 4:10 pm" or "12 Dec, 2:00 pm".</summary>
    public static string Label(DateTime utc, DateTime nowUtc)
    {
        var at = ToLocal(utc);
        var today = ToLocal(nowUtc).Date;
        var day = (at.Date - today).Days switch
        {
            0 => "today",
            1 => "tomorrow",
            -1 => "yesterday",
            _ => at.ToString("d MMM", CultureInfo.InvariantCulture),
        };
        return $"{day}, {at.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant()}";
    }

    /// <summary>"Tuesday 29 December 2026, 12:10 pm": the exact time, for an email that may be read much later.</summary>
    public static string Full(DateTime utc) => $"{ToLocal(utc).ToString("dddd d MMMM yyyy", CultureInfo.InvariantCulture)}, {Clock(utc)}";

    /// <summary>"14 December".</summary>
    public static string Day(DateTime utc) => ToLocal(utc).ToString("d MMMM", CultureInfo.InvariantCulture);

    /// <summary>"Today, 8:14 am", "Yesterday, 4:10 pm" or "14 December, 2:00 pm": when something happened, for residents.</summary>
    public static string When(DateTime utc, DateTime nowUtc) => $"{DayWord(utc, nowUtc) ?? Day(utc)}, {Clock(utc)}";

    /// <summary>The short form for messages: "Just now", "25 min ago", "9:40 am" today, "Yesterday" or "14 December".</summary>
    public static string Since(DateTime utc, DateTime nowUtc)
    {
        var minutes = (int)(nowUtc - utc).TotalMinutes;
        if (minutes is >= 0 and < 60) return minutes < 2 ? "Just now" : $"{minutes} min ago";
        return DayWord(utc, nowUtc) switch { "Today" => Clock(utc), { } word => word, _ => Day(utc) };
    }

    /// <summary>"Today", "Yesterday", "12 Dec", and "12 Dec 2025" for another year.</summary>
    public static string DayOnly(DateOnly day, DateTime nowUtc)
    {
        var today = Today(nowUtc);
        return (day.DayNumber - today.DayNumber) switch
        {
            0 => "Today",
            -1 => "Yesterday",
            _ => day.ToString(day.Year == today.Year ? "d MMM" : "d MMM yyyy", CultureInfo.InvariantCulture),
        };
    }

    private static string? DayWord(DateTime utc, DateTime nowUtc) =>
        (ToLocal(utc).Date - ToLocal(nowUtc).Date).Days switch { 0 => "Today", -1 => "Yesterday", _ => null };

    public static string Clock(DateTime utc) => ToLocal(utc).ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant();
}
