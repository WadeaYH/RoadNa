namespace RoadNa.Web.Infrastructure;

/// <summary>The one icon of a kind of problem, the same on every screen (an id in the _Icons sprite, styled by .ri in base.css).</summary>
public static class CategoryLook
{
    /// <summary>Found from words in the category's name, so a new category still gets a fitting picture. A road when none match.</summary>
    public static string Icon(string category)
    {
        var name = category.ToLowerInvariant();
        if (name.Contains("light") || name.Contains("signal")) return "i-report-lamp";      // before "sign", which is inside "signal"
        if (name.Contains("water") || name.Contains("drain")) return "i-report-drain";
        if (name.Contains("park") || name.Contains("tree")) return "i-report-tree";
        if (name.Contains("rubbish") || name.Contains("debris") || name.Contains("waste") || name.Contains("sanitation")) return "i-report-bag";
        if (name.Contains("sidewalk") || name.Contains("sign")) return "i-report-sign";
        return "i-report-road";
    }
}
