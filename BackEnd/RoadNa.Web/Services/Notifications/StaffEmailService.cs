using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Email;

namespace RoadNa.Web.Services.Notifications;

/// <summary>One line of "How we tell you". <see cref="What"/> says it for this role.</summary>
public sealed record EmailChoice(string Key, string Name, string What, bool On);

/// <summary>Which messages can also go out by email, and for whom. Every one is off until the person turns it on.</summary>
public static class EmailChoices
{
    public const string JobLate = "job-late";
    public const string Decision = "decision";
    public const string SentBack = "sent-back";

    public static readonly string[] JobLateKinds = [NotificationKinds.JobLate];
    public static readonly string[] DecisionKinds = [NotificationKinds.NewReport, NotificationKinds.WorkSubmitted, NotificationKinds.Reopened, NotificationKinds.Escalated];
    public static readonly string[] SentBackKinds = [NotificationKinds.JobReturned, NotificationKinds.JobTakenBack, NotificationKinds.WorkSentBack];

    /// <summary>Only what this role is ever told about: a switch that does nothing is not shown.</summary>
    public static IReadOnlyList<(string Key, string Name, string What)> For(string role) => role switch
    {
        Statuses.AppUserRole.Reviewer =>
        [
            (Decision, "A decision waits for me", "A new report, or a reopened one that needs a crew"),
            (SentBack, "A job was sent back", "A report needs another crew"),
        ],
        Statuses.AppUserRole.Supervisor =>
        [
            (JobLate, "A job is late", "One of your crews is past the deadline"),
            (Decision, "A decision waits for me", "Work is ready for your check"),
        ],
        Statuses.AppUserRole.Manager => [(Decision, "A decision waits for me", "A supervisor escalated a job to you")],
        Statuses.AppUserRole.TeamLeader => [(SentBack, "A job was sent back", "Your supervisor wants something corrected")],
        _ => [],
    };

    // Quiet at night in Jordan, from 9:00 pm to 6:30 am. Only a dangerous (critical) job is emailed then; the rest goes out in the morning.
    private static readonly TimeSpan QuietFrom = new(21, 0, 0), QuietUntil = new(6, 30, 0);

    public static bool IsQuiet(DateTime nowUtc) => AmmanTime.ToLocal(nowUtc).TimeOfDay is var time && (time >= QuietFrom || time < QuietUntil);
}

/// <summary>Email for staff messages: each person's choices, and sending what waits.</summary>
public interface IStaffEmailService
{
    /// <summary>False while email is not set up on this site: the choices are kept and nothing leaves.</summary>
    bool Ready { get; }
    Task<IReadOnlyList<EmailChoice>> ListChoicesAsync(int userId);
    Task<Result> SetChoiceAsync(int userId, string? key, bool on);
    /// <summary>Sends this city's waiting messages, at most one email for each message. Returns how many.</summary>
    Task<int> SendWaitingAsync(int cityId);
}

public sealed class StaffEmailService(
    INotificationRepository notifications,
    IRepository<AppUser> users,
    IRepository<UserSetting> settings,
    IEmailService email,
    IUnitOfWork unitOfWork,
    IOptions<SmtpOptions> smtp,
    IOptions<AppOptions> app,
    TimeProvider clock) : IStaffEmailService
{
    private const int AtOnce = 20;   // the next look, a minute later, takes the rest

    public bool Ready => smtp.Value.Enabled;

    public async Task<IReadOnlyList<EmailChoice>> ListChoicesAsync(int userId)
    {
        if (await users.FindAsync(userId) is not { } person) return [];
        var lines = EmailChoices.For(person.Role);
        if (lines.Count == 0) return [];
        var setting = await settings.FindAsync(userId);
        return lines.Select(l => new EmailChoice(l.Key, l.Name, l.What, l.Key switch
        {
            EmailChoices.JobLate => setting?.EmailJobLateSince,
            EmailChoices.Decision => setting?.EmailDecisionSince,
            _ => setting?.EmailSentBackSince,
        } is not null)).ToList();
    }

    public async Task<Result> SetChoiceAsync(int userId, string? key, bool on)
    {
        if (await users.FindAsync(userId) is not { } person || EmailChoices.For(person.Role).All(l => l.Key != key)) return Result.Fail("Choose one of the listed messages.");
        var setting = await settings.FindAsync(userId);
        if (setting is null) { setting = new UserSetting { UserId = userId }; settings.Add(setting); }

        // Turning on something that is on keeps its time, or a message that waits for the morning would be lost.
        DateTime? Since(DateTime? old) => on ? old ?? clock.GetUtcNow().UtcDateTime : null;
        switch (key)
        {
            case EmailChoices.JobLate: setting.EmailJobLateSince = Since(setting.EmailJobLateSince); break;
            case EmailChoices.Decision: setting.EmailDecisionSince = Since(setting.EmailDecisionSince); break;
            default: setting.EmailSentBackSince = Since(setting.EmailSentBackSince); break;
        }
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<int> SendWaitingAsync(int cityId)
    {
        // Marked and saved before anything is sent, under a lock: a second running copy of the site, or a stop in the middle, never sends one twice.
        var waiting = await unitOfWork.LockedAsync($"staff-email-{cityId}", async () =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var list = await notifications.ListToEmailAsync(now, EmailChoices.IsQuiet(now), AtOnce);
            foreach (var note in list) note.EmailedAt = now;
            await unitOfWork.SaveChangesAsync();
            return list;
        });

        foreach (var note in waiting)
        {
            if (string.IsNullOrEmpty(note.User.Email)) continue;
            var title = NotificationText.Title(note.Kind);
            var page = $"{app.Value.PublicUrl}{(note.User.Role == Statuses.AppUserRole.TeamLeader ? "/team" : "/admin")}/notifications";
            await email.SendAsync(note.User.Email, $"{title}: {note.Report!.Reference}", $"""
                Hello {CrewText.ShortName(note.User.FullName)},

                {title}.
                {note.Body}

                Open it on your notifications page: {page}

                You get this email because you turned it on there. You can turn it off on the same page.
                RoadNa JO
                """);
        }
        return waiting.Count;
    }
}
