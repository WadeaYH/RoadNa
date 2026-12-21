using System.Globalization;

namespace RoadNa.Web.Services.Briefings;

/// <summary>Small helpers so the facts read like normal English.</summary>
internal static class Say
{
    /// <summary>"1 report waits", "2 reports wait".</summary>
    public static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";
    public static string Money(decimal amount) => amount.ToString("N0", CultureInfo.InvariantCulture) + " JOD";
    public static string Date(DateTime utc) => Infrastructure.AmmanTime.ToLocal(utc).ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
    public static int Percent(decimal part, decimal whole) => whole <= 0 ? 0 : (int)Math.Round(100 * part / whole);
    public static int Days(TimeSpan span) => Math.Max(0, (int)span.TotalDays);
    public static string Ago(TimeSpan span) => span.TotalHours < 24 ? Count(Math.Max(1, (int)span.TotalHours), "hour", "hours") : Count(Days(span), "day", "days");

    /// <summary>A title a person typed, short and in quotes, on one line.</summary>
    public static string Title(string text)
    {
        var clean = string.Join(' ', text.Replace('"', '\'').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return $"\"{(clean.Length > 80 ? clean[..77].TrimEnd() + "..." : clean)}\"";
    }
}
