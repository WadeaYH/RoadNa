using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.ViewModels;

/// <summary>One message in the list of a staff or crew member. <see cref="Icon"/> and <see cref="Tone"/> (red, amber, violet, green, teal) say what kind of news it is.</summary>
public sealed record StaffNote(int Id, bool CanOpen, string Title, string Body, DateTime At, bool Unread, bool Asks, string Icon, string Tone)
{
    public static StaffNote From(Notification n, bool asks)
    {
        var (icon, tone) = LookOf(n.Kind);
        return new(n.Id, n.ReportId is not null || n.Kind is NotificationKinds.CrewChanged or NotificationKinds.VolunteerAnswered or NotificationKinds.VolunteerAdAnswered, NotificationText.Title(n.Kind), n.Body, n.CreatedAt, !n.IsRead, asks, icon, tone);
    }

    private static (string Icon, string Tone) LookOf(string kind) => kind switch
    {
        NotificationKinds.Escalated => ("i-warning", "red"),
        NotificationKinds.JobLate => ("i-schedule", "red"),
        NotificationKinds.CrewAsked => ("i-groups", "red"),
        NotificationKinds.JobReturned or NotificationKinds.JobTakenBack or NotificationKinds.Reopened => ("i-refresh", "red"),
        NotificationKinds.WorkSentBack or NotificationKinds.TaskPaused => ("i-refresh", "amber"),
        NotificationKinds.DeadlineMoved => ("i-schedule", "amber"),
        NotificationKinds.WorkSubmitted => ("i-check-circle", "violet"),
        NotificationKinds.EscalationDecided => ("i-gavel", "teal"),
        NotificationKinds.ProposalDecided or NotificationKinds.VoteEndedEarly or NotificationKinds.VoteCancelled => ("i-votes", "teal"),
        NotificationKinds.NewTask => ("i-truck", "teal"),
        NotificationKinds.NewReport => ("i-spot", "teal"),
        NotificationKinds.PhotoAdded => ("i-photo-camera", "teal"),
        NotificationKinds.CrewChanged or NotificationKinds.VolunteerAnswered or NotificationKinds.VolunteerAdAnswered => ("i-groups", "teal"),
        NotificationKinds.JobMessage => ("i-chat", "teal"),
        _ => ("i-bell", "teal"),
    };
}

/// <summary>One page of messages: what needs the person comes first. <see cref="Unread"/> counts every unread message.
/// <see cref="Base"/> is /admin/notifications or /team/notifications. <see cref="Email"/> is empty for a role that has no email choices.</summary>
public sealed record StaffNotificationsPage(Paged<StaffNote> Notes, int Asking, int Unread, IReadOnlyList<EmailChoice> Email, bool EmailReady, DateTime Now, string Base)
{
    public IReadOnlyList<StaffNote> NeedsYou => Notes.Items.Where(n => n.Asks).ToList();
    public IReadOnlyList<StaffNote> Rest => Notes.Items.Where(n => !n.Asks).ToList();

    public string Status => (Asking switch { 0 => "Nothing needs you now.", 1 => "1 needs you.", _ => $"{Asking} need you." })
        + (Unread == 0 ? " You have read everything." : $" {Unread} not read yet.");
}
