namespace RoadNa.Web.Infrastructure;

/// <summary>The three steps the public sees (Received, In progress, Fixed) and the look of each category on the public screens.</summary>
public static class PublicText
{
    /// <summary>The CSS key and the words for a report stage: review and waiting are "Received", crew work is "In progress", closed is "Fixed".</summary>
    public static (string Key, string Label) Status(string stage) => stage switch
    {
        Statuses.ReportStage.Review or Statuses.ReportStage.Waiting => ("submitted", "Received"),
        Statuses.ReportStage.Closed => ("resolved", "Fixed"),
        _ => ("progress", "In progress"),
    };

    /// <summary>The map pin colour for a stage.</summary>
    public static string Tone(string stage) => Status(stage).Key switch { "submitted" => "slate", "resolved" => "green", _ => "amber" };

    /// <summary>Icon and thumbnail style for a category, found from words in its name so new categories still get a fitting look.</summary>
    public static (string Icon, string Thumb) Look(string category)
    {
        var name = category.ToLowerInvariant();
        if (name.Contains("light") || name.Contains("signal")) return ("i-lightbulb", "light");
        if (name.Contains("water") || name.Contains("drain")) return ("i-water-drop", "ramp");
        if (name.Contains("park") || name.Contains("tree")) return ("i-park", "park");
        if (name.Contains("rubbish") || name.Contains("debris") || name.Contains("waste")) return ("i-delete", "park");
        if (name.Contains("sidewalk") || name.Contains("sign")) return ("i-walk", "ramp");
        return ("i-construction", "road");
    }

    /// <summary>"Yesterday", "3 days ago", "2 hrs ago": how long ago, the way residents say it.</summary>
    public static string Ago(DateTime then, DateTime now)
    {
        var span = now - then;
        if (span.TotalMinutes < 60) return span.TotalMinutes < 2 ? "Just now" : $"{(int)span.TotalMinutes} min ago";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours} {((int)span.TotalHours == 1 ? "hr" : "hrs")} ago";
        var days = (int)span.TotalDays;
        return days == 1 ? "Yesterday" : $"{days} days ago";
    }
}
