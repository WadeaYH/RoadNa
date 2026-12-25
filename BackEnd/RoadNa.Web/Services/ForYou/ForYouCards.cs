using System.Text.RegularExpressions;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.ForYou;

/// <summary>One thing "For you" can show. <see cref="Key"/> is also the name of its subject when somebody asks the AI about it.</summary>
/// <param name="Asked">The subject in a sentence: "You asked the AI about late jobs".</param>
/// <param name="Roles">Who may open its page, next to the super admin. The same list as on the page's controller.</param>
/// <param name="Pages">Opening one of these pages counts for this card.</param>
/// <param name="About">What the number is, for the sentence the model may write.</param>
public sealed record ForYouCardInfo(string Key, string Title, string Href, string Action, string Asked, string[] Roles, string[] Pages, string About);

/// <summary>A card with its place in the order, and why it is there.</summary>
public sealed record ForYouPick(ForYouCardInfo Card, string Why, int Uses);

/// <summary>
/// The rules of "For you", all in one place and without a database, so they can be tested.
/// They use only counts: which pages a person opened, and the subject (never the words) of what they asked the AI.
/// </summary>
public static class ForYouCards
{
    public const int Shown = 3, WeeksCounted = 4, WeeksKept = 8, WeeksToLearn = 2, UsesToLearn = 10;
    /// <summary>A question says more about what somebody needs than opening a page does.</summary>
    private const int QuestionWeight = 3;

    private const string Supervisor = Statuses.AppUserRole.Supervisor, Manager = Statuses.AppUserRole.Manager, Reviewer = Statuses.AppUserRole.Reviewer;

    public static readonly IReadOnlyList<ForYouCardInfo> All =
    [
        new("late", "Late jobs", "/admin/sla-orders", "Open Deadlines", "late jobs", [Supervisor, Manager], ["sla-orders"], "open jobs whose deadline has passed"),
        new("check", "Waiting for a check", "/admin/check-work", "Check work", "checking work", [Supervisor, Manager], ["check-work"], "finished jobs that a supervisor must still check"),
        new("review", "Reports to review", "/admin/review-assign", "Review them", "new reports", [Reviewer, Supervisor, Manager], ["review-assign"], "new reports from residents that nobody has reviewed yet"),
        new("money", "Left in the budgets", "/admin/finance", "Open the budget", "money", [Manager], ["finance"], "money the departments can still spend on repairs this year"),
        new("votes", "Votes that wait for you", "/admin/community", "Decide", "votes", [Manager], ["community"], "community votes that are closed and need a decision"),
        new("offers", "New offers to help", "/admin/volunteers", "See the offers", "volunteers", [Manager, Supervisor, Reviewer], ["volunteers"], "offers from volunteers that nobody has answered yet"),
        new("crews", "Crews free now", "/admin/crews", "Open Crews", "crews", [Manager, Supervisor], ["crews", "people", "vehicles"], "crews that can take a job now"),
        new("fixed", "Fixed this week", "/admin/archive", "See the archive", "fixed reports", [Supervisor, Manager, Reviewer], ["archive"], "reports that were fixed in the last seven days"),
        new("areas", "Reports from the busiest area", "/admin/heatmap", "Open the heat map", "areas", [Manager], ["heatmap"], "the part of the city with the most reports"),
    ];

    /// <summary>The pages that are counted, with their names in the menu.</summary>
    public static readonly IReadOnlyDictionary<string, string> Pages = new Dictionary<string, string>
    {
        ["sla-orders"] = "Deadlines", ["check-work"] = "Check work", ["review-assign"] = "Review and assign", ["finance"] = "Budget and costs",
        ["community"] = "Community votes", ["volunteers"] = "Volunteer work", ["crews"] = "Crews", ["people"] = "People", ["vehicles"] = "Vehicles",
        ["archive"] = "Archive", ["heatmap"] = "Heat map",
    };

    /// <summary>The roles that have the dashboard.</summary>
    public static bool HasDashboard(string? role) => role is Supervisor or Manager or Statuses.AppUserRole.Admin;

    public static bool MayOpen(ForYouCardInfo card, string role) => role == Statuses.AppUserRole.Admin || card.Roles.Contains(role);

    /// <summary>The three cards of somebody RoadNa does not know yet.</summary>
    public static string[] Usual(string role) => role switch
    {
        Supervisor => ["check", "late", "crews"],
        Manager => ["late", "money", "votes"],
        _ => ["late", "review", "votes"],
    };

    public static string UsualFor(string role) => $"Usual for a {(role == Statuses.AppUserRole.Admin ? "super admin" : role)}.";

    /// <summary>The Sunday this week started, in Jordan.</summary>
    public static DateOnly WeekOf(DateTime nowUtc)
    {
        var today = DateOnly.FromDateTime(AmmanTime.ToLocal(nowUtc));
        return today.AddDays(-(int)today.DayOfWeek);
    }

    /// <summary>
    /// Every card this role may open, the most needed first, and whether the person used RoadNa enough to learn from.
    /// Before that (the first two weeks, or too little use) the usual three of the role come first.
    /// </summary>
    public static (IReadOnlyList<ForYouPick> Order, bool Learned) Rank(string role, IEnumerable<UserActivity> activity, DateOnly week)
    {
        var mine = activity.Where(a => a.Role == role).ToList();
        var counted = mine.Where(a => a.WeekStart > week.AddDays(-7 * WeeksCounted)).ToList();
        int Sum(string kind, string name) => counted.Where(a => a.Kind == kind && a.Name == name).Sum(a => a.Times);

        var usual = Usual(role);
        var cards = All.Where(c => MayOpen(c, role)).Select(card =>
        {
            var page = card.Pages.Select(p => (Name: p, Times: Sum(Statuses.UserActivityKind.Page, p))).MaxBy(p => p.Times);
            var opened = card.Pages.Sum(p => Sum(Statuses.UserActivityKind.Page, p));
            var asked = Sum(Statuses.UserActivityKind.Subject, card.Key);
            var why = opened + asked == 0 ? UsualFor(role)
                : asked * QuestionWeight >= opened ? $"You asked the AI about {card.Asked} {Times(asked)}."
                : $"You opened {Pages[page.Name]} {Times(page.Times)}.";
            return (Pick: new ForYouPick(card, why, opened + asked), Score: opened + asked * QuestionWeight, Usual: Array.IndexOf(usual, card.Key) is >= 0 and var i ? i : usual.Length);
        }).ToList();

        var learned = mine.Count > 0 && mine.Min(a => a.WeekStart) <= week.AddDays(-7 * WeeksToLearn) && cards.Sum(c => c.Pick.Uses) >= UsesToLearn;
        return learned
            ? (cards.OrderByDescending(c => c.Score).ThenBy(c => c.Usual).Select(c => c.Score == 0 && c.Usual == usual.Length ? c.Pick with { Why = "You use the others less." } : c.Pick).ToList(), true)
            : (cards.OrderBy(c => c.Usual).Select(c => c.Pick with { Why = c.Usual < usual.Length ? UsualFor(role) : "Shown because you hid another one." }).ToList(), false);
    }

    private static string Times(int n) => n switch { 1 => "once", 2 => "twice", _ => $"{n} times" };

    // The first subject that fits wins, so the narrow ones stand before the wide ones ("the cost of a crew" is about money).
    private static readonly (string Key, Regex English, string[] Arabic)[] Subjects =
    [
        ("money", Words("money|budgets?|costs?|spen[dt]|spending|jod|dinars?|prices?|pay"), ["ميزاني", "موازن", "تكلف", "تكالي", "دينار", "المال"]),
        ("votes", Words("votes?|voting|proposals?|community"), ["تصويت", "صوت", "اقتراح"]),
        ("offers", Words("volunteers?|volunteering"), ["تطوع"]),
        ("late", Words("late|overdue|deadlines?|on time|how fast|response times?|due"), ["متأخر", "تأخ", "مهلة", "المهل", "موعد", "متى يجب"]),
        ("check", Words("checks?|checking|approves?|approved|sent back|send back|rework"), ["فحص", "اعتماد", "موافق"]),
        ("review", Words("reviews?|reviewers?|duplicates?|priority|priorities|new reports?"), ["مراجع", "أولوي", "مكرر"]),
        ("areas", Words("areas?|neighbou?rhoods?|heat map|busiest"), ["منطق", "مناطق", "الأحياء"]),
        ("crews", Words("crews?|teams?|vehicles?|trucks?"), ["فريق", "فرق", "طاقم", "طواقم", "مركب"]),
        ("fixed", Words("fixed|repaired|archive|closed"), ["أرشيف", "مغلق", "تم إصلاح"]),
    ];

    private static Regex Words(string words) => new($@"\b(?:{words})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>What a question is about, or null. Only this name is kept, never the question.</summary>
    public static string? SubjectOf(string question) =>
        Subjects.FirstOrDefault(s => s.English.IsMatch(question) || s.Arabic.Any(question.Contains)).Key;
}
