using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>What the "Report an issue" screen shows: the types of problem to choose from.</summary>
public sealed record CreateReportPage(IReadOnlyList<CategoryTile> Categories);

/// <summary>One tile of the type picker. The icon is chosen from the name; unknown names get a plain one.</summary>
public sealed record CategoryTile(int Id, string Name, string Keywords, string Icon, string Hint)
{
    public static CategoryTile From(Category c) => new(c.Id, c.Name, c.Keywords ?? "", IconFor(c.Name), HintFor(c.Name));

    private static string IconFor(string name) => name switch
    {
        var n when n.Contains("Road") => "i-construction",
        var n when n.Contains("Light") => "i-lightbulb",
        var n when n.Contains("Rubbish") || n.Contains("Sanitation") => "i-delete",
        var n when n.Contains("Park") || n.Contains("Tree") => "i-park",
        var n when n.Contains("Water") || n.Contains("Drain") => "i-water-drop",
        var n when n.Contains("Sidewalk") => "i-walk",
        _ => "i-place",
    };

    private static string HintFor(string name) => name switch
    {
        var n when n.Contains("Road") => "Potholes, cracks, sinkholes",
        var n when n.Contains("Light") => "Dark, flickering or broken",
        var n when n.Contains("Rubbish") || n.Contains("Sanitation") => "Overflowing bins, dumping",
        var n when n.Contains("Park") || n.Contains("Tree") => "Fallen branches, damage",
        var n when n.Contains("Water") || n.Contains("Drain") => "Blocked drains, leaks",
        var n when n.Contains("Sidewalk") => "Broken paving, fallen signs",
        _ => "",
    };
}
