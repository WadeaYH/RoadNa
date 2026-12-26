using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Work;

/// <summary>The rule and the words of "Ask for a crew". The message to the reviewers is also the record of who asked and when,
/// so it starts with the name; <see cref="Asker"/> reads it back.</summary>
public static class CrewAsk
{
    /// <summary>The same report can be asked for again only after this time, so the reviewers are not flooded.</summary>
    public static readonly TimeSpan Again = TimeSpan.FromHours(4);

    private const string Asks = " asks for a crew for ";

    public static string Body(string name, Report report) => $"{name}{Asks}{report.Reference}: {report.Title}";

    public static string Asker(string body) => body.IndexOf(Asks, StringComparison.Ordinal) is var end and > 0 ? body[..end] : "A colleague";

    public static bool MayAsk(DateTime? lastAskedAt, DateTime now) => lastAskedAt is not { } at || at + Again <= now;
}

/// <summary>A manager, a supervisor or the super admin asks the city's reviewers to find a crew for a report that waits for one.</summary>
public interface ICrewAskService
{
    /// <summary>True when somebody in the city this person works in can read the question.</summary>
    Task<bool> HasReviewerAsync();
    /// <summary>Sends the question to every active reviewer of the report's city. The resident is not told.</summary>
    Task<Result> AskAsync(int reportId, int personId);
}

public sealed class CrewAskService(
    IReportRepository reports, INotificationRepository notes, IRepository<AppUser> users,
    INotificationService notifications, IUnitOfWork unitOfWork, ICurrentUser current, TimeProvider clock) : ICrewAskService
{
    public const string NoReviewer = "This city has no reviewer yet.";

    public Task<bool> HasReviewerAsync() =>
        users.AnyAsync(u => u.MunicipalityId == current.MunicipalityId && u.Role == Statuses.AppUserRole.Reviewer && u.IsActive);

    // The lock keeps two people who press at the same moment from both being told "sent".
    public Task<Result> AskAsync(int reportId, int personId) => unitOfWork.LockedAsync($"crew-ask-{reportId}", async () =>
    {
        // The report and the person are checked here too, not only by the page: the right role, in the report's own city.
        var report = await reports.FindAsync(reportId);
        var person = await users.FindAsync(personId);
        if (report is null || CityOf(person) is not int cityId || cityId != report.MunicipalityId) return Result.Fail("Report not found.");
        if (report.Stage != Statuses.ReportStage.Waiting) return Result.Fail("This report does not wait for a crew any more.");

        var now = clock.GetUtcNow().UtcDateTime;
        var last = (await notes.ListAsync(n => n.ReportId == reportId && n.Kind == NotificationKinds.CrewAsked)).MaxBy(n => n.Id);
        if (last is not null && !CrewAsk.MayAsk(last.CreatedAt, now))
            return Result.Fail($"{CrewAsk.Asker(last.Body)} already asked, {AmmanTime.Label(last.CreatedAt, now)}. You can ask again 4 hours later.");

        var reviewers = await users.ListAsync(u => u.MunicipalityId == cityId && u.Role == Statuses.AppUserRole.Reviewer && u.IsActive);
        if (reviewers.Count == 0) return Result.Fail(NoReviewer);

        foreach (var reviewer in reviewers) notifications.Send(reviewer.Id, report, NotificationKinds.CrewAsked, CrewAsk.Body(person!.FullName, report));
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    private int? CityOf(AppUser? person) => person is not { IsActive: true } ? null : person.Role switch
    {
        Statuses.AppUserRole.Supervisor or Statuses.AppUserRole.Manager => person.MunicipalityId,
        Statuses.AppUserRole.Admin => current.MunicipalityId,   // the city they chose to work in
        _ => null,
    };
}
