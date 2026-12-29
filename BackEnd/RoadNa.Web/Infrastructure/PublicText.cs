namespace RoadNa.Web.Infrastructure;

/// <summary>The three steps the public sees (Received, In progress, Fixed) and their colours.</summary>
public static class PublicText
{
    /// <summary>The CSS key and the words for a report stage on the public pages. The words are the same as the resident's: <see cref="ReportStatus"/>.</summary>
    public static (string Key, string Label) Status(string stage)
    {
        var status = ReportStatus.Of(stage);
        return (status.Step switch { 1 => "submitted", 3 => "resolved", _ => "progress" }, status.Label);
    }

    /// <summary>The colour of a stage, the same on every public screen: teal Received, amber In progress, green Fixed.</summary>
    public static string Tone(string stage) => Status(stage).Key switch { "submitted" => "teal", "resolved" => "green", _ => "amber" };

    /// <summary>An example of each kind of problem for the home page, and its picture in /images/public/home, chosen like its icon.</summary>
    public static (string Title, string Picture) Example(string category) => CategoryLook.Icon(category) switch
    {
        "i-report-lamp" => ("A street lamp that went dark", "lights"),
        "i-report-drain" => ("A flooded street", "drains"),
        "i-report-tree" => ("A tree across the road", "trees"),
        "i-report-bag" => ("Rubbish left on the street", "rubbish"),
        "i-report-sign" => ("A sign about to fall", "signs"),
        _ => ("A pothole on a quiet street", "roads"),
    };

    private static readonly string[] Words = ["No", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve"];

    /// <summary>A small number as a word that starts a sentence: "Eleven". Above twelve it stays a number.</summary>
    public static string Word(int n) => n < Words.Length ? Words[n] : n.ToString(System.Globalization.CultureInfo.InvariantCulture);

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
