using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Areas.Team.ViewModels;

/// <summary>What the main button of a job does: send a step, open the camera, tell the leader, or nothing (someone else has the next move).</summary>
public enum CrewStepKind { Post, Photo, Tell, Wait }

/// <summary>
/// The one next move of a job, for the person who looks at it. Today and the job page both draw it, so they never disagree.
/// The rules themselves are in WorkOrderService; this only says which button fits: no "Start work" before the before photo,
/// no sending before a new after photo, and only the leader moves the job on.
/// </summary>
public sealed record CrewStep(CrewStepKind Kind, string Label, string Icon, string Hint, string? Do = null, string? PhotoKind = null, string? Locked = null)
{
    public static CrewStep? For(string status, bool isLeader, bool hasBefore, bool hasNewAfter, bool reworked, string leader, string supervisor) => status switch
    {
        Statuses.WorkOrderStatus.Assigned when isLeader => new(CrewStepKind.Post, "On my way", "i-truck", "Press it when the crew leaves.", Do: "on-my-way"),
        Statuses.WorkOrderStatus.Assigned => Wait($"{leader} presses On my way when the crew leaves."),

        Statuses.WorkOrderStatus.OnWay when isLeader => new(CrewStepKind.Post, "I've arrived", "i-location-on", "Then take the before photo.", Do: "arrived"),
        Statuses.WorkOrderStatus.OnWay => Wait($"{leader} presses I've arrived when the crew is there."),

        Statuses.WorkOrderStatus.Arrived or Statuses.WorkOrderStatus.InProgress when !hasBefore =>
            new(CrewStepKind.Photo, "Take the before photo", "i-photo-camera", "Take it before you touch anything.", PhotoKind: Statuses.WorkPhotoKind.Before, Locked: "Before photo needed first"),
        Statuses.WorkOrderStatus.Arrived when isLeader => new(CrewStepKind.Post, "Start work", "i-construction", "The before photo is in.", Do: "start"),
        Statuses.WorkOrderStatus.Arrived => Wait($"The before photo is in. {leader} starts the work."),

        Statuses.WorkOrderStatus.SentBack when isLeader => new(CrewStepKind.Post, "Start again", "i-construction", "Read the reason first. Then fix it and take a new after photo.", Do: "start"),
        Statuses.WorkOrderStatus.SentBack => Wait($"Read the reason. {leader} starts the work again."),

        Statuses.WorkOrderStatus.InProgress when !hasNewAfter =>
            new(CrewStepKind.Photo, reworked ? "Take a new after photo" : "Take the after photo", "i-photo-camera", "Stand in the same spot as the before photo.", PhotoKind: Statuses.WorkPhotoKind.After,
                Locked: reworked ? "New after photo needed first" : "After photo needed first"),
        Statuses.WorkOrderStatus.InProgress when isLeader => new(CrewStepKind.Post, "Send for checking", "i-send", $"{supervisor} compares the two photos.", Do: "submit"),
        Statuses.WorkOrderStatus.InProgress => new(CrewStepKind.Tell, $"Tell {leader} it is ready", "i-chat", $"Only {leader} can send the job. Your message is saved as a note."),
        _ => null,
    };

    private static CrewStep Wait(string hint) => new(CrewStepKind.Wait, "", "i-hourglass", hint);

    /// <summary>The five steps of a job, and where this one is (5 = every step is done).</summary>
    public static readonly string[] Names = ["New", "Drive", "Arrive", "Work", "Check"];
    public static int At(string status) => status switch
    {
        Statuses.WorkOrderStatus.OnWay => 1,
        Statuses.WorkOrderStatus.Arrived => 2,
        Statuses.WorkOrderStatus.InProgress or Statuses.WorkOrderStatus.SentBack => 3,
        Statuses.WorkOrderStatus.Checking => 4,
        Statuses.WorkOrderStatus.Approved => 5,
        _ => 0,
    };
}

/// <summary>The big amber card: the job to do now. <see cref="Step"/> is null for people who only look.</summary>
public sealed record FocusJob(RoadNa.Web.Services.Work.TaskCard Card, DateTime Now, CrewStep? Step, bool CanAct)
{
    /// <summary>"Working since 12:20 pm", "On the way since 9:05 am", or why this job comes first.</summary>
    public string State => Card.Order.Status switch
    {
        Statuses.WorkOrderStatus.InProgress => Since("Working"),
        Statuses.WorkOrderStatus.Arrived => Since("On site"),
        Statuses.WorkOrderStatus.OnWay => Since("On the way"),
        Statuses.WorkOrderStatus.SentBack => "Sent back, fix this first",
        _ => Card.Report.Priority == Statuses.ReportPriority.Critical ? "Emergency, go now"
            // "Late" and "2 h left" stand beside the button already.
            : Card.Turn is { Reason: RoadNa.Web.Services.Work.CrewReason.Close or RoadNa.Web.Services.Work.CrewReason.Paused } turn ? $"Next job, {turn.Words(Now, !CanAct)!.ToLowerInvariant()}" : "Next job",
    };
    public bool Urgent => Card.Order.Status == Statuses.WorkOrderStatus.SentBack
        || (Card.Order.Status == Statuses.WorkOrderStatus.Assigned && Card.Report.Priority == Statuses.ReportPriority.Critical);
    private string Since(string word) => Card.StepAt is { } at ? $"{word} since {AmmanTime.Clock(at)}" : word;
}

/// <summary>The top bar of a job page on the crew's phone: back, the job number and its time, and a call to the supervisor.
/// <see cref="IsHeading"/>: the bar is the heading of the page itself ("My vehicle").</summary>
public sealed record CrewBar(string Title, string Sub, string Back, string BackLabel, string? Phone, string? PhoneName, bool IsHeading = false);
