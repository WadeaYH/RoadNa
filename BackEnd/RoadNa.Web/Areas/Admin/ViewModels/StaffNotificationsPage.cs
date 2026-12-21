using RoadNa.Web.Data.Entities;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>One message in a staff member's list.</summary>
public sealed record StaffNote(string Title, string Body, DateTime At, bool Unread)
{
    public static StaffNote From(Notification n) => new(TitleFor(n.Kind), n.Body, n.CreatedAt, !n.IsRead);

    private static string TitleFor(string kind) => kind switch
    {
        NotificationKinds.NewReport => "New report to review",
        NotificationKinds.TaskPaused => "A job was paused",
        NotificationKinds.NewTask => "New job for your crew",
        NotificationKinds.WorkSubmitted => "Work is ready to check",
        NotificationKinds.WorkSentBack => "Work was sent back",
        NotificationKinds.JobReturned => "A crew returned a job",
        NotificationKinds.Escalated => "A report was escalated",
        NotificationKinds.EscalationDecided => "An escalation was decided",
        NotificationKinds.Reopened => "A report was reopened",
        NotificationKinds.ProposalDecided => "A community proposal was decided",
        NotificationKinds.DeadlineMoved => "A deadline moved",
        _ => "Update",
    };
}

public sealed record StaffNotificationsPage(IReadOnlyList<StaffNote> Today, IReadOnlyList<StaffNote> Earlier, int Unread);
