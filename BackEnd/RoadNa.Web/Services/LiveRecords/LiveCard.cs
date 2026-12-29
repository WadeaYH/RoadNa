using System.Text.Json;
using System.Text.Json.Serialization;

namespace RoadNa.Web.Services.LiveRecords;

/// <summary>The shapes of a card. <see cref="None"/>: the answer keeps its text and only gets the quiet line under it.</summary>
public static class LiveShape { public const string Rows = "rows", Money = "money", Tiles = "tiles", None = "none"; }

/// <summary>The colour of a tag or a bar. It always stands beside words that say the same.</summary>
public static class LiveTone { public const string Late = "late", Soon = "soon", Good = "good"; }

/// <summary>One line of a list. <paramref name="Reference"/> is not on the card, only in the copied text; with it the page of the report is found when the card is shown.</summary>
/// <param name="Page">The page the row opens, when it is not a report's page.</param>
public sealed record LiveRow(string Icon, string Title, string Small, string Tag, string? Tone = null, string? Reference = null, string? Page = null);

/// <param name="Percent">How much of the budget is spent, as on the Budget page. Null without a budget: then there is no bar.</param>
public sealed record LivePart(string Name, string Say, int? Percent = null, string? Tone = null);

public sealed record LiveTile(int Number, string Name);

/// <summary>
/// The card under a live answer. The website builds it from the records it read, never the model. It is saved with the source, so an old chat looks the same later.
/// Every word in it is plain text: the script encodes it.
/// </summary>
/// <param name="Foot">The quiet line under the card: "Live records, 2:48 pm".</param>
/// <param name="More">"10 of 25 are shown here", when the list has more than the card.</param>
/// <param name="Page">The page of the whole list, only when the role may open it, with the words of the link.</param>
public sealed record LiveCard(string Shape, string Foot, bool Arabic = false, IReadOnlyList<LiveRow>? Rows = null, string? More = null,
    string? Big = null, string? Unit = null, string? Say = null, IReadOnlyList<LivePart>? Parts = null, IReadOnlyList<LiveTile>? Tiles = null,
    string? Page = null, string? PageName = null)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>Null for an answer from before there were cards, and for text that is not a card.</summary>
    public static LiveCard? FromJson(string? json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonSerializer.Deserialize<LiveCard>(json, Options); }
        catch (JsonException) { return null; }
    }
}
