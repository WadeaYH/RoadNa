using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>One message in a staff member's list. <see cref="Icon"/> and <see cref="Tone"/> (red, amber, violet, green, teal) say what kind of news it is.</summary>
public sealed record StaffNote(int Id, bool CanOpen, string Title, string Body, DateTime At, bool Unread, string Icon, string Tone)
{
    public static StaffNote From(Notification n)
    {
        var (icon, tone) = LookOf(n.Kind);
        return new(n.Id, n.ReportId is not null, TitleFor(n.Kind), n.Body, n.CreatedAt, !n.IsRead, icon, tone);
    }

    private static (string Icon, string Tone) LookOf(string kind) => kind switch
    {
        NotificationKinds.Escalated => ("i-warning", "red"),
        NotificationKinds.JobReturned or NotificationKinds.Reopened => ("i-refresh", "red"),
        NotificationKinds.WorkSentBack or NotificationKinds.TaskPaused => ("i-refresh", "amber"),
        NotificationKinds.DeadlineMoved => ("i-clock", "amber"),
        NotificationKinds.WorkSubmitted => ("i-check-circle", "violet"),
        NotificationKinds.EscalationDecided => ("i-gavel", "teal"),
        NotificationKinds.ProposalDecided => ("i-votes", "teal"),
        NotificationKinds.NewTask => ("i-truck", "teal"),
        NotificationKinds.NewReport => ("i-spot", "teal"),
        NotificationKinds.CrewChanged => ("i-groups", "teal"),
        _ => ("i-bell", "teal"),
    };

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
        NotificationKinds.CrewChanged => "A crew changed",
        _ => "Update",
    };
}

/// <summary>One page of messages, split at the start of today. <see cref="Unread"/> counts every unread message.</summary>
public sealed record StaffNotificationsPage(Paged<StaffNote> Notes, int Unread, DateTime TodayStart)
{
    public IReadOnlyList<StaffNote> Today => Notes.Items.Where(n => n.At >= TodayStart).ToList();
    public IReadOnlyList<StaffNote> Earlier => Notes.Items.Where(n => n.At < TodayStart).ToList();
}
