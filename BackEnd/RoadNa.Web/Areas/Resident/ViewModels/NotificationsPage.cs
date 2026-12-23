using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>One message in the list, with what its icon and its link should be.</summary>
public sealed record NoteRow(string Kind, string Title, string Body, DateTime At, bool Unread, int? ReportId)
{
    public static NoteRow From(Notification n) => new(n.Kind, TitleFor(n.Kind), WithoutDate(n), n.CreatedAt, !n.IsRead, n.ReportId);

    public string Icon => Kind switch
    {
        NotificationKinds.Fixed => "i-check-circle-fill",
        NotificationKinds.InProgress => "i-construction",
        NotificationKinds.DeadlineMoved => "i-clock",
        NotificationKinds.Rejected or NotificationKinds.Merged => "i-info",
        NotificationKinds.Comment => "i-chat",
        NotificationKinds.ProposalDecided => "i-votes",
        NotificationKinds.PolicyChanged or NotificationKinds.VolunteerAnswer or NotificationKinds.VolunteerInvite => "i-hand",
        _ => "i-done",
    };

    /// <summary>Where the message leads: the report, the votes, volunteer work, or nowhere.</summary>
    public string? Link => ReportId is { } id ? $"/resident/report-details/{id}" : Kind switch
    {
        NotificationKinds.ProposalDecided => "/resident/community",
        NotificationKinds.PolicyChanged or NotificationKinds.VolunteerInvite => "/resident/volunteer",
        NotificationKinds.VolunteerAnswer => "/resident/volunteer?tab=mine",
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
        NotificationKinds.DeadlineMoved => "The repair takes longer",
        NotificationKinds.ProposalDecided => "The city decided on a vote",
        NotificationKinds.PolicyChanged => "The volunteer policy changed",
        NotificationKinds.VolunteerAnswer => "The city answered you",
        NotificationKinds.VolunteerInvite => "The city asks for your help",
        _ => "Update on your report",
    };
}

public sealed record NotificationsPage(IReadOnlyList<NoteRow> Today, IReadOnlyList<NoteRow> Before, int Unread, DateTime Now);
