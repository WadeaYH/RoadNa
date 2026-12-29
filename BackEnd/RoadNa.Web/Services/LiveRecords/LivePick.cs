using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.LiveRecords;

/// <summary>The words of the person. <paramref name="Before"/>: the question it goes on from ("and in Bayt Ras?"), or null.</summary>
public sealed partial record LiveAsked(string Question, string? Before = null)
{
    public bool Arabic => ArabicLetter().IsMatch(Question);

    [GeneratedRegex(@"[\u0600-\u06FF]")] private static partial Regex ArabicLetter();
}

/// <summary>Something a question can ask for, and a row can have: a priority, an area, a crew, a step.</summary>
/// <param name="Words">How the records say it: "critical priority", "in Downtown".</param>
/// <param name="Phrases">How a person asks for it.</param>
public sealed record LiveMark(string Kind, string Key, string Words, params string[] Phrases)
{
    public bool Is(LiveMark other) => Kind == other.Kind && Key == other.Key;
}

/// <summary>
/// Which rows of a list a question is about. Fixed rules, no model: every word of the question must be known, as a word of the list, as an everyday word
/// or as something the rows can have. One unknown word ("near", "not", "yesterday") and it is not <see cref="Sure"/>: then no card is shown.
/// </summary>
public sealed partial record LivePick(bool Sure, IReadOnlyList<LiveMark> Asked, bool First)
{
    public static readonly LivePick All = new(true, [], false);
    private static readonly LivePick Unsure = new(false, [], false);

    public bool Everything => Sure && !First && Asked.Count == 0;
    public string Words => string.Join(", ", Asked.Select(a => a.Words));

    public bool Asks(string kind, string key) => Asked.Any(a => a.Kind == kind && a.Key == key);

    /// <summary>"critical or high" is one of both; "critical, in Downtown" is both at once.</summary>
    public bool Takes(IEnumerable<LiveMark> marks) => Asked.GroupBy(a => a.Kind).All(kind => kind.Any(a => marks.Any(a.Is)));

    /// <param name="marks">Everything the rows have, and what may be asked although no row has it now.</param>
    /// <param name="own">The words of the list itself, with a comma between them: "late, deadline, job".</param>
    /// <param name="first">The words that ask for one row, the first by time: "oldest, longest".</param>
    public static LivePick Read(LiveAsked? asked, IEnumerable<LiveMark> marks, string own, string first = "")
    {
        if (asked is null) return All;
        var known = marks.SelectMany(m => m.Phrases.Select(p => (Mark: m, Text: Plain(p)))).Where(p => p.Text.Length > 2).Distinct().OrderByDescending(p => p.Text.Length).ToList();
        var now = Read(asked.Question, known, own, first);
        // "Which of them ..." after a question about some rows means those rows. That cannot be read from the new words, so it is not sure.
        return asked.Before is { } before && !Read(before, known, own, first).Everything ? Unsure : now;
    }

    private static LivePick Read(string question, List<(LiveMark Mark, string Text)> known, string own, string first)
    {
        var text = Plain(question);
        var found = new List<LiveMark>();
        // The longest first: "Roads Crew 4" is a crew, not the Roads department.
        foreach (var (mark, phrase) in known)
        {
            if (!text.Contains(phrase, StringComparison.Ordinal)) continue;
            text = text.Replace(phrase, " ");
            if (!found.Any(mark.Is)) found.Add(mark);
        }
        var one = false;
        foreach (var phrase in Phrases(first))
        {
            if (!text.Contains(phrase, StringComparison.Ordinal)) continue;
            text = text.Replace(phrase, " ");
            one = true;
        }
        foreach (var phrase in Phrases(own).Concat(Everyday)) text = text.Replace(phrase, " ");
        return string.IsNullOrWhiteSpace(text) ? new LivePick(true, found, one) : Unsure;
    }

    private static IEnumerable<string> Phrases(string list) => list.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Plain).OrderByDescending(p => p.Length);

    /// <summary>
    /// Small letters, no marks, one form of each Arabic letter and no "ال", with two spaces between the words. So a phrase is found only as whole words,
    /// also when it stands right after another one.
    /// </summary>
    internal static string Plain(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c is 'ـ' or '\'' or '\u2019') continue;
            plain.Append(c switch { 'ى' => 'ي', 'ة' => 'ه', 'ٱ' => 'ا', _ when char.IsDigit(c) => (char)('0' + (int)char.GetNumericValue(c)), _ when char.IsLetter(c) => c, _ => ' ' });
        }
        var words = plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => Article().Replace(w, ""));
        return $" {string.Join("  ", words)} ";
    }

    // "المتأخرة", "والمتأخرة", "بالموعد", "للفحص": the word without "the".
    [GeneratedRegex(@"^(?:[وبفك]?ال|لل)(?=\w{2})")] private static partial Regex Article();

    // Words that say nothing about which rows. "not", "without", "except", "most" and "yesterday" are left out on purpose.
    private static readonly string[] Everyday = Phrases(
        "a, an, the, of, in, on, at, for, to, with, by, and, or, is, are, am, be, do, does, have, has, there, right now, now, currently, at the moment, today, please, show me, show, list, tell me, give me, "
        + "me, us, i, we, you, my, our, your, their, its, his, her, all, any, all of, only, just, still, exactly, that, which, what, whats, what are, who, where, how many, how much, how long, how, many, much, number, "
        + "names, name, it, them, they, those, these, this, ones, one, can, see, city, municipality, so, also, about, what about, how about, each, every, current, get, need, want, know, "
        + "كم, ما, ماذا, ماهي, ماهو, هي, هو, هل, أي, أية, التي, الذي, الذين, أين, الآن, حاليا, اليوم, في, من, عن, على, مع, لدينا, عندنا, عندي, لدي, لنا, هناك, يوجد, توجد, عدد, عددها, كل, جميع, كلها, اعرض, أظهر, "
        + "أرني, لي, أعطني, قائمة, هذه, هذا, هم, منها, منهم, و, أو, مدينة, بلدية, فقط, وما, وكم, وفي, ومن, وهل, أسماء, وأي, وماذا, ماذا عن").ToArray();

    // ---------- What rows can have ----------
    public static LiveMark Priority(string priority) => new("priority", priority, $"{priority} priority", priority switch
    {
        Statuses.ReportPriority.Critical => ["critical", "critical priority", "emergency", "emergencies", "حرج", "حرجة", "حرجا"],
        Statuses.ReportPriority.High => ["high", "high priority", "عالية", "أولوية عالية"],
        Statuses.ReportPriority.Medium => ["medium", "medium priority", "متوسطة", "أولوية متوسطة"],
        _ => ["low", "low priority", "منخفضة", "أولوية منخفضة"],
    });

    public static IEnumerable<LiveMark> Priorities =>
        new[] { Statuses.ReportPriority.Critical, Statuses.ReportPriority.High, Statuses.ReportPriority.Medium, Statuses.ReportPriority.Low }.Select(Priority);

    public static IEnumerable<LiveMark> Area(string? area) => string.IsNullOrWhiteSpace(area) ? [] : [new("area", area, $"in {area}", area)];
    public static LiveMark Crew(string crew) => new("crew", crew, $"with {crew}", crew);

    public static LiveMark Step(string status) => new("step", status, status switch
    {
        Statuses.WorkOrderStatus.Assigned => "not started",
        Statuses.WorkOrderStatus.InProgress => "being fixed",
        _ => WorkStatusText.Label(status).ToLowerInvariant(),
    }, status switch
    {
        Statuses.WorkOrderStatus.Assigned => ["not started", "not started yet", "new task", "new tasks", "لم تبدأ", "لم يبدأ"],
        Statuses.WorkOrderStatus.OnWay => ["on the way", "في الطريق"],
        Statuses.WorkOrderStatus.Arrived => ["on site", "في الموقع"],
        Statuses.WorkOrderStatus.InProgress => ["being fixed", "in progress", "being worked on", "قيد الإصلاح", "قيد التنفيذ"],
        Statuses.WorkOrderStatus.SentBack => ["sent back", "came back", "أعيدت", "أعيد"],
        Statuses.WorkOrderStatus.Checking => ["waiting for a check", "wait for a check", "waits for a check", "to check", "being checked", "تنتظر الفحص", "ينتظر الفحص"],
        _ => [],
    });

    public static IEnumerable<LiveMark> Steps => new[] { Statuses.WorkOrderStatus.Assigned, Statuses.WorkOrderStatus.OnWay, Statuses.WorkOrderStatus.Arrived,
        Statuses.WorkOrderStatus.InProgress, Statuses.WorkOrderStatus.SentBack, Statuses.WorkOrderStatus.Checking }.Select(Step);

    public static readonly LiveMark IsLate = new("time", "late", "late", "late", "overdue", "past the deadline", "past their deadline", "متأخر", "متأخرة", "متأخرا", "تأخرت");
    public static readonly LiveMark IsEscalated = new("raised", "escalated", "escalated to the manager", "escalated", "escalated to the manager", "escalated to me", "مصعدة", "المصعدة");
}
