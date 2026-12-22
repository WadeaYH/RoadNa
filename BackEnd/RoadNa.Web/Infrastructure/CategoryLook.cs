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
}
