using RoadNa.Web.Data.Entities;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>One message in the list, with what its icon and its link should be.</summary>
public sealed record NoteRow(string Kind, string Title, string Body, DateTime At, bool Unread, int? ReportId)
{
    public static NoteRow From(Notification n) => new(n.Kind, TitleFor(n.Kind), n.Body, n.CreatedAt, !n.IsRead, n.ReportId);

    public string Icon => Kind switch
    {
        NotificationKinds.Fixed => "i-check-circle-fill",
        NotificationKinds.InProgress => "i-construction",
        NotificationKinds.Rejected or NotificationKinds.Merged => "i-info",
        NotificationKinds.Comment => "i-thumb-up",
        _ => "i-done",
    };

    private static string TitleFor(string kind) => kind switch
    {
        NotificationKinds.Received => "We got your report",
        NotificationKinds.InProgress => "A team took on your report",
        NotificationKinds.Fixed => "Your report is fixed",
        NotificationKinds.Rejected => "Your report was not accepted",
        NotificationKinds.Merged => "Your report joined another one",
        NotificationKinds.Reopened => "Report reopened",
        NotificationKinds.Comment => "New comment on a report",
        NotificationKinds.DeadlineMoved => "The deadline moved",
        _ => "Update on your report",
    };
}

public sealed record NotificationsPage(IReadOnlyList<NoteRow> Today, IReadOnlyList<NoteRow> Earlier, int Unread);
