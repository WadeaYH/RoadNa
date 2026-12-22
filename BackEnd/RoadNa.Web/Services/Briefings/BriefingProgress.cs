using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Briefings;

/// <summary>
/// What the card says once steps are done. Plain rules, no model: the morning's text stays, but the headline and the level follow the real work.
/// </summary>
public static class BriefingProgress
{
    /// <summary>More than this is not a plan for one day. The other steps are for this week.</summary>
    public const int StepsForToday = 3;

    /// <summary>The city's steps in order, with at most three for today. Decided for the whole city, so a step has the same day on every page.</summary>
    public static List<BriefingAction> Plan(IEnumerable<BriefingAction> actions) =>
        actions.OrderBy(a => a.When == "today" ? 0 : 1).Select((a, i) => i < StepsForToday || a.When != "today" ? a : a with { When = "this_week" }).ToList();

    /// <summary>The level of the card: urgent only while a step for today is open.</summary>
    public static string Level(IReadOnlyList<BriefingStep> steps, IEnumerable<BriefingFact> saved, IEnumerable<BriefingFact> now)
    {
        if (steps.Any(s => s is { When: "today", Done: null })) return BriefingLevel.Urgent;
        if (steps.Count > 0 && steps.All(s => s.Done is not null)) return Attention(now) is null ? BriefingLevel.Good : BriefingLevel.Watch;
        var worst = BriefingLevel.Worst(saved.Select(f => f.Level));
        return worst == BriefingLevel.Urgent ? BriefingLevel.Watch : worst;
    }

    /// <summary>The headline and the text after at least one step is done; null while none is.</summary>
    public static (string Headline, string Text)? Story(IReadOnlyList<BriefingStep> steps, string analysis, IEnumerable<BriefingFact> now, DateTime writtenAt, DateTime nextAt, DateTime clock)
    {
        var done = steps.Count(s => s.Done is not null);
        if (done == 0) return null;
        var today = steps.Where(s => s.When == "today").ToList();
        var goal = today.Count > 0 ? today : steps;
        if (goal.All(s => s.Done is not null))
        {
            var time = today.Count > 0 ? "for today" : "for this week";
            var headline = goal.Count switch { 1 => $"The step {time} is done", 2 => $"Both steps {time} are done", var n => $"All {Word(n)} steps {time} are done" };
            var next = $"The next analysis comes {AmmanTime.Label(nextAt, clock).Replace(",", " at")}.";
            return (headline, Attention(now) is { } still ? $"{still.Text} {next}" : next);
        }
        var first = steps.First(s => s.Done is null).Title;
        var word = Word(done);
        return ($"{char.ToUpperInvariant(word[0])}{word[1..]} {(done == 1 ? "step" : "steps")} done. Next, {char.ToLowerInvariant(first[0])}{first[1..]}",
            $"{(IsThisMorning(writtenAt, clock) ? "This morning" : "Earlier")}: {analysis}");
    }

    private static bool IsThisMorning(DateTime writtenAt, DateTime clock) =>
        AmmanTime.ToLocal(writtenAt).Date == AmmanTime.ToLocal(clock).Date && AmmanTime.ToLocal(writtenAt).Hour < 12;

    // The most serious thing that is true right now, or null when nothing is.
    private static BriefingFact? Attention(IEnumerable<BriefingFact> now) =>
        now.Where(f => f.Level is BriefingLevel.Urgent or BriefingLevel.Watch).OrderBy(f => BriefingLevel.Rank(f.Level)).FirstOrDefault();

    private static string Word(int n) => n switch
    {
        1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven", 8 => "eight", 9 => "nine", _ => n.ToString(),
    };
}
