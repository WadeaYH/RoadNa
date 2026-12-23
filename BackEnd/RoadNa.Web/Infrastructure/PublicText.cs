namespace RoadNa.Web.Infrastructure;

/// <summary>The three steps the public sees (Received, In progress, Fixed) and the look of each category on the public screens.</summary>
public static class PublicText
{
    /// <summary>The CSS key and the words for a report stage on the public pages. The words are the same as the resident's: <see cref="ReportStatus"/>.</summary>
    public static (string Key, string Label) Status(string stage)
    {
        var status = ReportStatus.Of(stage);
        return (status.Step switch { 1 => "submitted", 3 => "resolved", _ => "progress" }, status.Label);
    }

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

    /// <summary>An example of each kind of problem for the home page, and its picture in /images/public/home. Null for a category the page has no picture of.</summary>
    public static (string Title, string Picture)? Example(string category) => Look(category).Icon switch
    {
        "i-lightbulb" => ("A street lamp that went dark", "lights"),
        "i-water-drop" => ("A flooded street", "drains"),
        "i-park" => ("A tree across the road", "trees"),
        "i-delete" => ("Rubbish left on the street", "rubbish"),
        "i-walk" => ("A sign about to fall", "signs"),
        "i-construction" => ("A pothole on a quiet street", "roads"),
        _ => null,
    };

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
