using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;

namespace RoadNa.Web.Services.AiCards;

/// <summary>One thing the AI found. <see cref="Tone"/> is good, mind or bad.</summary>
public sealed record CardFact(string Tone, string Text);

/// <summary>
/// The card as the review page shows it. <see cref="State"/>: none (never asked), waiting, late (the AI did not answer yet, it is asked again), done or failed.
/// </summary>
public sealed record ReportCard(
    string State, bool MayAsk, string? Tone = null, string? Advice = null, string? Suggestion = null, string? Shows = null, string? Explanation = null, int? Confidence = null,
    IReadOnlyList<CardFact>? Facts = null, int? CategoryId = null, string? Kind = null, string? Priority = null, string? Urgency = null, string? Foot = null);

/// <summary>The rules and the sentences of the card for a new report. The model only wrote <c>Shows</c> and <c>Explanation</c>.</summary>
public static class ReportCards
{
    public const int Photos = 3;
    /// <summary>A resident who keeps changing a report does not keep the graphics card busy: after this many cards only the reviewer can ask.</summary>
    public const int PerReport = 6;
    public const int MaxTries = 20;

    private static readonly Dictionary<string, CardFact> Match = new()
    {
        ["agree"] = new("good", "The photos fit the words"), ["partly"] = new("mind", "The photos fit a part of the words"),
        ["different"] = new("bad", "The photos show something else"), ["cannot_tell"] = new("mind", "The photos do not show enough"),
    };
    private static readonly Dictionary<string, CardFact> WordsClear = new()
    {
        ["clear"] = new("good", "The words are clear"), ["partly"] = new("mind", "The words leave something out"), ["unclear"] = new("bad", "The words are not clear"),
    };
    private static readonly Dictionary<string, CardFact> Quality = new()
    {
        ["good"] = new("good", "The photos are clear"), ["too_dark"] = new("bad", "The photos are too dark"),
        ["too_blurred"] = new("bad", "The photos are blurred"), ["too_far"] = new("bad", "The photos were taken too far away"),
    };
    private static readonly Dictionary<string, CardFact> Danger = new()
    {
        ["none"] = new("good", "No danger seen"), ["small"] = new("good", "Only a small danger seen"),
        ["real"] = new("mind", "Someone can get hurt here"), ["life"] = new("bad", "Danger to life"),
    };
    private static readonly string[] ReportAdvice = [Statuses.AiCardAdvice.Accept, Statuses.AiCardAdvice.Photo, Statuses.AiCardAdvice.Look];

    /// <summary>The answer when every part of it can be used, otherwise null: then it is asked again later.</summary>
    public static AiReportCheckReply? Read(AiReportCheckReply? reply, IReadOnlyCollection<int> categoryIds)
    {
        if (reply is null || string.IsNullOrWhiteSpace(reply.Shows)) return null;
        var known = Has(Match, reply.Match) && Has(WordsClear, reply.Words) && Has(Quality, reply.Quality) && Has(Danger, reply.Danger)
            && ReportAdvice.Contains(reply.Advice) && Statuses.ReportPriority.All.Contains(reply.Priority) && reply.Confidence is >= 0 and <= 100
            && reply.CategoryId is int kind && categoryIds.Contains(kind);
        return known ? reply with { Shows = Cut(reply.Shows, 600), Explanation = Cut(reply.Explanation, 600), Model = Cut(reply.Model, 60) } : null;
    }

    public static ReportCard Show(AiCard? card, Report report, IReadOnlyDictionary<int, string> kinds, DateTime now)
    {
        var open = report.Stage is Statuses.ReportStage.Review or Statuses.ReportStage.Waiting;
        if (card is null || card.Result == Statuses.AiCardResult.Stopped) return new("none", open);
        if (card.FinishedAt is null) return card.Tries == 0 ? new("waiting", false) : new("late", open);   // late: the reviewer can say "Try now"
        if (card.Result != Statuses.AiCardResult.Done) return new("failed", open);

        var sameKind = card.CategoryId == report.CategoryId;
        var kind = kinds.GetValueOrDefault(card.CategoryId ?? 0, "");
        var (tone, advice, suggestion) = Advise(card, report, sameKind);
        var photos = (card.PhotoIds ?? "").Split('-', StringSplitOptions.RemoveEmptyEntries).Length;
        // Without a photo that fits, the kind and the urgency say nothing new, so the card does not offer them.
        var suggests = card.Advice == Statuses.AiCardAdvice.Accept;
        var facts = new List<CardFact> { Match[card.PhotoMatch!], WordsClear[card.WordsClear!], Quality[card.PhotoQuality!], Danger[card.Danger!] };
        if (suggests) facts.Insert(1, sameKind ? new("good", "The kind of work fits") : new("mind", $"Looks more like: {kind}"));
        return new("done", open, tone, advice, suggestion, card.Shows, string.IsNullOrEmpty(card.Explanation) ? null : card.Explanation, card.Confidence,
            facts, suggests ? card.CategoryId : null, suggests ? kind : null, suggests ? card.Priority : null, suggests ? CrewWord(card.Priority!) : null,
            $"Looked at {(photos == 1 ? "1 photo" : $"{photos} photos")}, {TimeAgo.Since(card.FinishedAt.Value, now)}.{(card.Outside ? " Read by an AI service on the internet (NVIDIA)." : "")}");
    }

    private static (string Tone, string Advice, string Suggestion) Advise(AiCard card, Report report, bool sameKind) => card.Advice switch
    {
        Statuses.AiCardAdvice.Look => ("bad", "Look closer", "The photos and the words are not about the same thing. Read both before you decide."),
        Statuses.AiCardAdvice.Photo when report.Stage == Statuses.ReportStage.Review => ("mind", "Ask for another photo", card.PhotoQuality switch
        {
            "too_dark" => "The photo is too dark to judge. Ask the resident for one with more light.",
            "too_blurred" => "The photo is blurred. Ask the resident for a sharp one.",
            "too_far" => "The photo is too far away. Ask the resident to go closer, if it is safe.",
            _ => "The photo does not show the problem well enough. Ask the resident for another one.",
        }),
        Statuses.AiCardAdvice.Photo => ("mind", "Look closer", "The photos do not show enough. Read the words before you choose a crew."),
        _ when card.Priority == Statuses.ReportPriority.Critical => ("bad", "Send a crew now", "It looks like danger to life. Check it and send a crew first."),
        _ when !sameKind => ("mind", "Check the kind of work", "The report looks right, but another department may have to fix it."),
        _ when card.WordsClear == "unclear" => ("mind", "Looks right", "The photo says more than the words. Look at it, then choose a crew."),
        _ => ("good", "Looks right", "Choose a crew and send it."),
    };

    private static string CrewWord(string priority) => char.ToUpperInvariant(priority[0]) + priority[1..];
    private static bool Has(Dictionary<string, CardFact> words, string? word) => word is not null && words.ContainsKey(word);
    private static string Cut(string? text, int most) => text is null ? "" : text.Trim() is var t && t.Length > most ? t[..most] : t;
}
