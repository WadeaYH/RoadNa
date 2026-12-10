namespace RoadNa.Web.Infrastructure;

/// <summary>"4 min ago", "2 hr ago", "3 days ago": the short way staff screens say when something happened.</summary>
public static class TimeAgo
{
    public static string Since(DateTime then, DateTime now)
    {
        var span = now - then;
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} min ago";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours} hr ago";
        var days = (int)span.TotalDays;
        return days == 1 ? "1 day ago" : $"{days} days ago";
    }
}
