namespace RoadNa.Web.Infrastructure;

/// <summary>Why a deadline was moved, in the same words where it is chosen and where it is read.</summary>
public static class DeadlineReasons
{
    public static readonly IReadOnlyList<(string Value, string Label)> All =
    [
        (Statuses.DeadlineExtensionReason.Materials, "Waiting for materials"), (Statuses.DeadlineExtensionReason.Weather, "Weather on site"),
        (Statuses.DeadlineExtensionReason.Emergency, "Crew moved to an emergency"), (Statuses.DeadlineExtensionReason.Access, "Road access blocked"),
        (Statuses.DeadlineExtensionReason.Other, "Another reason"),
    ];

    /// <summary>"Waiting for materials. The asphalt comes on Monday." With "another reason" and a note, the note alone says it.</summary>
    public static string Text(string reason, string? note)
    {
        var label = All.FirstOrDefault(r => r.Value == reason).Label ?? "Another reason";
        if (string.IsNullOrWhiteSpace(note)) return $"{label}.";
        var words = note.Trim();
        if (words[^1] is not ('.' or '!' or '?')) words += ".";
        return reason == Statuses.DeadlineExtensionReason.Other ? words : $"{label}. {words}";
    }
}
