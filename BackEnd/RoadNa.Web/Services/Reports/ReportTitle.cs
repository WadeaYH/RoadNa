namespace RoadNa.Web.Services.Reports;

public static class ReportTitle
{
    /// <summary>The wizard has no title box: the title is the first sentence of the description, cut to a sensible length.</summary>
    public static string From(string description)
    {
        description = (description ?? "").Trim();
        var end = description.IndexOfAny(['.', '!', '?', '\n']);
        var first = (end > 3 ? description[..end] : description).Trim();
        return first.Length <= 80 ? first : first[..80].TrimEnd() + "...";
    }
}
