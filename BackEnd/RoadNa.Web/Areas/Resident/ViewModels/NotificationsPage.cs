using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>One message in the list, with what its icon and its link should be.</summary>
public sealed record NoteRow(string Kind, string Title, string Body, DateTime At, bool Unread, int? ReportId, string? Category = null)
{
    public static NoteRow From(Notification n) => new(n.Kind, TitleFor(n.Kind), WithoutDate(n), n.CreatedAt, !n.IsRead, n.ReportId, n.Report?.Category?.Name);

    /// <summary>A message about a report shows that report's icon; the others show their subject.</summary>
    public string Icon => Category is not null ? CategoryLook.Icon(Category) : Kind switch
    {
        NotificationKinds.ProposalDecided or NotificationKinds.VoteEndedEarly or NotificationKinds.VoteCancelled => "i-report-vote",
        NotificationKinds.VolunteerInvite or NotificationKinds.VolunteerAsked or NotificationKinds.ThingChecked => "i-report-hand",
        NotificationKinds.VolunteerAnswer or NotificationKinds.VolunteerAskEnded => "i-report-talk",
        NotificationKinds.PolicyChanged => "i-report-paper",
        NotificationKinds.NameAsked => "i-account-circle",
        _ => "i-bell",
    };

    /// <summary>The small mark on a report's icon that says what happened, with its colour. Null when nothing is added.</summary>
    public (string Icon, string Tone)? Mark => Category is null ? null : Kind switch
    {
        NotificationKinds.InProgress => ("i-mark-work", "work"),
        NotificationKinds.DeadlineMoved => ("i-mark-late", "late"),
        NotificationKinds.Fixed => ("i-mark-ok", "ok"),
        NotificationKinds.Rejected => ("i-mark-no", "no"),
        NotificationKinds.Merged => ("i-mark-more", "more"),
        NotificationKinds.Comment or NotificationKinds.PhotoAsked => ("i-mark-talk", "talk"),
        _ => null,
    };

    public bool IsFixed => Kind == NotificationKinds.Fixed;

    /// <summary>Where the message leads: the report, the votes, volunteer work, or nowhere.</summary>
    public string? Link => ReportId is { } id ? $"/resident/report-details/{id}{(Kind == NotificationKinds.PhotoAsked ? "?photo=asked#report-photos" : "")}" : Kind switch
    {
        NotificationKinds.ProposalDecided or NotificationKinds.VoteEndedEarly or NotificationKinds.VoteCancelled => "/resident/community",
        NotificationKinds.NameAsked => "/resident/profile#details",
        NotificationKinds.PolicyChanged or NotificationKinds.VolunteerInvite or NotificationKinds.VolunteerAsked or NotificationKinds.VolunteerAskEnded => "/resident/volunteer",
        NotificationKinds.VolunteerAnswer or NotificationKinds.ThingChecked => "/resident/volunteer?tab=mine",
        _ => null,
    };

    // Messages saved before 22 December 2026 named a date. Residents must not see one, so an old message reads like a new one.
    private static string WithoutDate(Notification n)
    {
        var date = n.Kind == NotificationKinds.DeadlineMoved ? n.Body.IndexOf(" is now expected by ", StringComparison.Ordinal) : -1;
        return date < 0 ? n.Body : n.Body[..date] + " needs more time.";
    }

    private static string TitleFor(string kind) => kind switch
    {
        NotificationKinds.Received => ReportStatus.Received.Headline,
        NotificationKinds.InProgress => ReportStatus.InProgress.Headline,
        NotificationKinds.Fixed => ReportStatus.Fixed.Headline,
        NotificationKinds.Rejected => ReportStatus.Rejected.Headline,
        NotificationKinds.Merged => ReportStatus.Merged.Headline,
        NotificationKinds.Reopened => "Report reopened",
        NotificationKinds.Comment => "New comment on a report",
        NotificationKinds.PhotoAsked => "The city asks for a photo",
        NotificationKinds.DeadlineMoved => "The repair takes longer",
        NotificationKinds.ProposalDecided => "The city decided on a vote",
        NotificationKinds.VoteEndedEarly => "A vote ended early",
        NotificationKinds.VoteCancelled => "A vote was cancelled",
        NotificationKinds.PolicyChanged => "The volunteer rules changed",
        NotificationKinds.VolunteerAnswer => "The city answered you",
        NotificationKinds.ThingChecked => "RoadNa checked your offer",
        NotificationKinds.VolunteerInvite or NotificationKinds.VolunteerAsked => "The city asks for your help",
        NotificationKinds.VolunteerAskEnded => "The city does not need this help now",
        NotificationKinds.NameAsked => "What is your full name?",
        _ => "Update on your report",
    };
}

/// <summary>One page of messages, split at the start of today. <see cref="Unread"/> counts every unread message.</summary>
public sealed record NotificationsPage(Paged<NoteRow> Notes, bool UnreadOnly, int Unread, DateTime Now)
{
    public IReadOnlyList<NoteRow> Today => Notes.Items.Where(n => n.At >= AmmanTime.DayStart(Now)).ToList();
    public IReadOnlyList<NoteRow> Before => Notes.Items.Where(n => n.At < AmmanTime.DayStart(Now)).ToList();
}
