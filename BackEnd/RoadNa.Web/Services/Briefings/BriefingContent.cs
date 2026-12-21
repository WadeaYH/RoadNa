namespace RoadNa.Web.Services.Briefings;

/// <summary>How serious a fact is. Decided by the rules in the section classes, never by the model.</summary>
public static class BriefingLevel
{
    public const string Urgent = "urgent";
    public const string Watch = "watch";
    public const string Good = "good";
    public const string Info = "info";

    public static int Rank(string level) => level switch { Urgent => 0, Watch => 1, Good => 2, _ => 3 };
    public static string Worst(IEnumerable<string> levels) => levels.DefaultIfEmpty(Info).MinBy(Rank)!;
    /// <summary>When something of this level should be done.</summary>
    public static string When(string level) => level switch { Urgent => "today", Watch => "this_week", _ => "this_month" };
}

/// <summary>One true sentence about the city. <see cref="Next"/> is the step that is possible now, worked out from the real status.</summary>
public sealed record BriefingFact(string Id, string Level, string Text, string? Next = null);

/// <summary>A small headline figure on the card.</summary>
public sealed record BriefingMetric(string Label, string Value, string Level = BriefingLevel.Info);

/// <summary>One bar: <see cref="Percent"/> is its length, <see cref="Shown"/> the figure printed next to it.</summary>
public sealed record BriefingBar(string Label, int Percent, string Shown, string Level = BriefingLevel.Info);

/// <summary>What the database says about one subject. No facts = nothing to analyse yet.</summary>
public sealed record BriefingFigures(string Key, List<BriefingFact> Facts, List<BriefingMetric> Metrics, string BarsTitle, List<BriefingBar> Bars)
{
    public static BriefingFigures None(string key) => new(key, [], [], "", []);
}

/// <summary>A subject with its text: this is what is saved.</summary>
public sealed record BriefingPart(BriefingFigures Figures, string Headline, string Analysis);

/// <summary>Something to do, with the fact it comes from.</summary>
public sealed record BriefingAction(string Section, string FactId, string Title, string Why, string When);

/// <summary>The whole day's analysis of a city, saved as JSON in ai_briefing.content.</summary>
public sealed record BriefingContent(List<BriefingPart> Parts, List<BriefingAction> Actions);
