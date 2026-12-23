using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>What the "Report an issue" screen shows: the types of problem to choose from.</summary>
public sealed record CreateReportPage(IReadOnlyList<CategoryTile> Categories);

/// <summary>One tile of the type picker. The icon is chosen from the name; unknown names get a plain one.</summary>
public sealed record CategoryTile(int Id, string Name, string Keywords, string Icon, string Hint)
{
    public static CategoryTile From(Category c) => new(c.Id, c.Name, c.Keywords ?? "", CategoryLook.Icon(c.Name), HintFor(c.Name));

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
