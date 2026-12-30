namespace RoadNa.Web.Services.Notifications;

/// <summary>The title of a staff or crew message: the same words on the page and in the email.</summary>
public static class NotificationText
{
    public static string Title(string kind) => kind switch
    {
        NotificationKinds.NewReport => "New report to review",
        NotificationKinds.TaskPaused => "A job was paused",
        NotificationKinds.NewTask => "New job for your crew",
        NotificationKinds.WorkSubmitted => "Work is ready to check",
        NotificationKinds.WorkSentBack => "Work was sent back",
        NotificationKinds.JobReturned => "A crew returned a job",
        NotificationKinds.JobTakenBack => "A job was taken back",
        NotificationKinds.JobMessage => "Message about a job",
        NotificationKinds.JobLate => "A job is late",
        NotificationKinds.CrewAsked => "A report needs a crew",
        NotificationKinds.PhotoAdded => "The resident added a photo",
        NotificationKinds.Escalated => "A report was escalated",
        NotificationKinds.EscalationDecided => "An escalation was decided",
        NotificationKinds.Reopened => "A report was reopened",
        NotificationKinds.ProposalDecided => "A community proposal was decided",
        NotificationKinds.VoteEndedEarly => "A vote ended early",
        NotificationKinds.VoteCancelled => "A vote was cancelled",
        NotificationKinds.DeadlineMoved => "A deadline moved",
        NotificationKinds.CrewChanged => "A crew changed",
        NotificationKinds.VolunteerAnswered or NotificationKinds.VolunteerAdAnswered => "A volunteer answered you",
        _ => "Update",
    };
}
