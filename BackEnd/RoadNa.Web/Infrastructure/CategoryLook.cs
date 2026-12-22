namespace RoadNa.Web.Infrastructure;

/// <summary>The icon of a kind of problem on the staff screens (an id in the _Icons sprite).</summary>
public static class CategoryLook
{
    public static string Icon(string category) =>
        category.Contains("Light") ? "i-lightbulb"
        : category.Contains("Rubbish") ? "i-delete"
        : category.Contains("Park") ? "i-park"
        : category.Contains("Sidewalk") ? "i-walk"
        : category.Contains("Water") ? "i-water-drop"
        : "i-construction";

    /// <summary>The picture inside a report's pin on every map: line icons that stay clear at a small size.</summary>
    public static string Pin(string category) =>
        category.Contains("Light") ? "i-pin-lamp"
        : category.Contains("Rubbish") ? "i-pin-bin"
        : category.Contains("Park") ? "i-pin-tree"
        : category.Contains("Sidewalk") ? "i-walk"
        : category.Contains("Water") ? "i-pin-drop"
        : "i-pin-road";
}
