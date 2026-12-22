namespace RoadNa.Web.Services.Briefings;

/// <summary>
/// What a step is about: its kind and the thing it is about, for example "review:RN-2026-0001". The same rules that write a step
/// also say which keys are still to do, so a page can tell a finished step without asking the model.
/// </summary>
public static class StepKey
{
    public const string Review = "review", FindCrew = "crew", FirstCrew = "first-crew";
    public const string Late = "late", Finish = "finish", Decision = "decision", Check = "check", Ask = "ask";
    public const string Round = "round";
    public const string SetBudgets = "budgets", OverBudget = "over", FastSpending = "fast";
    public const string Decide = "decide";
    public const string Application = "application", Offer = "offer";

    public static string Of(string kind, object id) => $"{kind}:{id}";

    /// <summary>The report a fact asks a decision about, or null when it asks for something else.</summary>
    public static string? DecisionOn(BriefingFact fact) =>
        fact.About?.FirstOrDefault(key => key.StartsWith(Decision + ":"))?[(Decision.Length + 1)..];

    /// <summary>How a step ended when the rules no longer know the thing it was about.</summary>
    private static string Ended(string key) => key[..key.IndexOf(':')] switch
    {
        Review => "It is reviewed.",
        FindCrew => "It no longer waits for a crew.",
        FirstCrew => "The city has a crew now.",
        Check => "It is checked.",
        Late or Finish or Ask or Decision => "The job is closed.",
        Round => "Too few repairs are open there now to plan a round.",
        SetBudgets => "The budget is set.",
        OverBudget => "It is within its budget again.",
        FastSpending => "Its spending fits the calendar again.",
        Decide => "The decision is published.",
        Application or Offer => "Nobody waits for this answer now.",
        _ => "It is no longer open.",
    };

    /// <summary>How the step of a saved fact ended, or null while it is still to do (or when that cannot be checked).</summary>
    public static string? DoneText(BriefingFact saved, Dictionary<string, string?>? now)
    {
        if (now is null || saved.About is not { Count: > 0 } about) return null;
        var ends = about.Select(key => now.TryGetValue(key, out var text) ? text : Ended(key)).ToList();
        return ends.Contains(null) ? null : ends[0];
    }
}
