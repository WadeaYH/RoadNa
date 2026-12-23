using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Figures;

/// <summary>
/// The live counts on the staff sidebar, for the signed-in person's city: reports waiting for review, jobs waiting for
/// the supervisor's check, late jobs, and escalations waiting for this manager. <see cref="BellText"/> and
/// <see cref="BellHref"/> say what the bell means for this role (it is the same count as one of the badges).
/// </summary>
public sealed record StaffBadges(int ToReview, int ToCheck, int Late, int Escalations, string BellText, string BellHref, int BellCount, StaffWorkCard? Work = null, int UnreadNotes = 0);

/// <summary>One count on the sidebar work card. <see cref="Alert"/> marks the line that needs attention now.</summary>
public sealed record StaffWorkLine(int Count, string Text, bool Alert);

/// <summary>
/// The work card that fills the short sidebar of a reviewer (their queue and today's shift) or a supervisor (their checks).
/// Other roles have a full menu and no card.
/// </summary>
public sealed record StaffWorkCard(string Title, string Href, string LinkText, IReadOnlyList<StaffWorkLine> Lines, IReadOnlyList<string> Today);

public interface IStaffBadgeService
{
    Task<StaffBadges> GetAsync();
}

public sealed class StaffBadgeService(IReportRepository reports, IFigureRepository figures, IOverviewRepository overview, IStaffWorkRepository work, INotificationService notes, ICurrentUser user, TimeProvider clock) : IStaffBadgeService
{
    private Task<StaffBadges>? _loaded;

    /// <summary>The menu and the top bar both show the counts: they are read once per request.</summary>
    public Task<StaffBadges> GetAsync() => _loaded ??= LoadAsync();

    private async Task<StaffBadges> LoadAsync()
    {
        var stages = await reports.CountByStageAsync();
        var toReview = stages.GetValueOrDefault(Statuses.ReportStage.Review);
        var toCheck = stages.GetValueOrDefault(Statuses.ReportStage.Checking);
        var late = (await figures.ListOverdueAsync(clock.GetUtcNow().UtcDateTime)).Count;
        var escalations = user.Role == Statuses.AppUserRole.Manager && user.UserId is int me ? (await overview.ListEscalationsAsync(me)).Count : 0;

        // The bell carries the one count that is this role's next piece of work.
        var (text, href, count) = user.Role switch
        {
            Statuses.AppUserRole.Reviewer => (Count(toReview, "report", "to review"), "/admin/review-assign", toReview),
            Statuses.AppUserRole.Supervisor => (Count(toCheck, "job", "to check"), "/admin/check-work", toCheck),
            Statuses.AppUserRole.Manager => (Count(escalations, "escalation", "waiting for you"), "/admin/dashboard", escalations),
            _ => (Count(late, "late job", "across the cities"), "/admin/sla-orders", late),
        };
        var unread = user.UserId is int me2 ? await notes.CountUnreadAsync(me2) : 0;
        return new StaffBadges(toReview, toCheck, late, escalations, text, href, count, await WorkCardAsync(stages, toReview, toCheck), unread);
    }

    private async Task<StaffWorkCard?> WorkCardAsync(Dictionary<string, int> stages, int toReview, int toCheck)
    {
        if (user.UserId is not int me) return null;
        var now = clock.GetUtcNow().UtcDateTime;
        var today = AmmanTime.ToUtc(AmmanTime.ToLocal(now).Date);   // "today" starts at midnight in Jordan

        if (user.Role == Statuses.AppUserRole.Reviewer)
        {
            var queue = await work.GetReviewQueueAsync();
            var reviewed = await work.CountReviewedByAsync(me, today);
            return new StaffWorkCard("Your queue", "/admin/review-assign", "Open the queue",
            [
                new(toReview, "to review", false),
                new(queue.Urgent, "critical or high", queue.Urgent > 0),
                new(stages.GetValueOrDefault(Statuses.ReportStage.Waiting), "waiting for a free crew", false),
            ],
            [
                $"You reviewed {Plural(reviewed, "report")} today.",
                queue.OldestAt is DateTime oldest ? $"The oldest report has waited {Waited(now - oldest)}." : "Nothing is waiting for review.",
            ]);
        }

        if (user.Role == Statuses.AppUserRole.Supervisor)
        {
            var checkedToday = await work.CountChecksByAsync(me, today);
            return new StaffWorkCard("Your checks", "/admin/check-work", "Open Check work",
            [
                new(toCheck, "waiting for your check", toCheck > 0),
                new(await work.CountSentBackAsync(), "sent back for rework", false),
            ],
            [$"You checked {Plural(checkedToday, "job")} today."]);
        }

        return null;
    }

    private static string Plural(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";

    /// <summary>"12 min", "3 hours", "2 days": how long something has waited, without "ago".</summary>
    public static string Waited(TimeSpan span) =>
        span.TotalMinutes < 1 ? "under a minute"
        : span.TotalMinutes < 60 ? $"{(int)span.TotalMinutes} min"
        : span.TotalHours < 24 ? Plural((int)span.TotalHours, "hour")
        : Plural((int)span.TotalDays, "day");

    private static string Count(int n, string noun, string rest) => n == 0 ? $"No {noun}s {rest}" : $"{n} {noun}{(n == 1 ? "" : "s")} {rest}";
}
