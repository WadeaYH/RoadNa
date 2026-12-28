namespace RoadNa.Web.Infrastructure;

/// <summary>
/// The ready notes on a crew's job: what this kind of work usually ends with, then the general ones. They are only words for the note box:
/// the crew can change them, and nothing is stored but the note. A category that is not in the list gets the general ones.
/// </summary>
public static class CrewAnswers
{
    /// <summary>The one answer that means more than its words: Check work marks a job whose crew wrote it.</summary>
    public const string Temporary = "Temporary fix";

    public static readonly IReadOnlyList<string> General = ["Area made safe", "Extra material needed", "Need a second team", "Road reopened"];

    // The category names are the ones of CategorySeeder.
    private static readonly Dictionary<string, string[]> ByCategory = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Roads & Potholes"] = ["Filled with asphalt", "Edge repaired", "Surface leveled", Temporary],
        ["Lights & Signals"] = ["Lamp replaced", "Wiring repaired", "Signal working again", Temporary],
        ["Rubbish & Debris"] = ["Rubbish collected", "Bin emptied", "Street swept", "Debris removed"],
        ["Parks & Trees"] = ["Branch removed", "Tree trimmed", "Bench repaired", Temporary],
        ["Water & Drains"] = ["Drain unblocked", "Leak stopped", "Cover replaced", Temporary],
        ["Sidewalks & Signs"] = ["Paving repaired", "Curb repaired", "Sign put back", Temporary],
    };

    public static IReadOnlyList<string> For(string category) => [.. ByCategory.GetValueOrDefault(category.Trim(), []), .. General];

    public static bool SaysTemporary(string note) => note.Contains(Temporary, StringComparison.OrdinalIgnoreCase);
}
