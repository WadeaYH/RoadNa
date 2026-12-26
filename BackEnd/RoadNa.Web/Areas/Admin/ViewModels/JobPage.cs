using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>One point on the job's road: its name and when it was reached (null when it was not, or is not known).</summary>
public sealed record JobStep(string Name, DateTime? At);

/// <summary>One job for the staff: where it is, its photos and place, the time left, the crew and the messages.</summary>
public sealed record JobPage(JobSheet Sheet, string Role, int Me, DateTime Now)
{
    public TaskDetail Detail => Sheet.Detail;
    public string Status => Detail.Order.Status;
    public bool Open => Statuses.OpenWorkOrderStatuses.Contains(Status);
    public bool Approved => Status == Statuses.WorkOrderStatus.Approved;
    public bool Returned => Status == Statuses.WorkOrderStatus.Returned;
    public bool Late => Open && Detail.DueAt < Now;
    private bool Theirs => Sheet.Crew?.Supervisor?.Id == Me;

    /// <summary>The next page for this person, when there is one: the check for the crew's supervisor, a new crew for the reviewer.</summary>
    public (string Text, string Href)? Next
    {
        get
        {
            var number = Uri.EscapeDataString(Detail.Report.Reference);
            if (Status == Statuses.WorkOrderStatus.Checking && Theirs) return ("Check the work", $"/admin/check-work?q={number}");
            if (Returned && Detail.Report.Stage == Statuses.ReportStage.Waiting && Role == Statuses.AppUserRole.Reviewer) return ("Choose a new crew", $"/admin/review-assign?q={number}");
            return null;
        }
    }

    /// <summary>The deadline after "Give 1 more hour" (the same rule as EscalationService.GiveHourAsync).</summary>
    public string HourMore => TimeOnly((Detail.DueAt < Now ? Now : Detail.DueAt).AddHours(1));

    public int At => Status switch
    {
        Statuses.WorkOrderStatus.OnWay => 2,
        Statuses.WorkOrderStatus.Arrived or Statuses.WorkOrderStatus.InProgress or Statuses.WorkOrderStatus.SentBack => 3,
        Statuses.WorkOrderStatus.Checking => 4,
        Statuses.WorkOrderStatus.Approved => 5,
        _ => 1,
    };

    /// <summary>The colour of the road: what the state means, as everywhere on the site.</summary>
    public string Tone => Status switch
    {
        Statuses.WorkOrderStatus.SentBack => "red",
        Statuses.WorkOrderStatus.Checking => "violet",
        Statuses.WorkOrderStatus.Approved => "green",
        Statuses.WorkOrderStatus.Returned => "slate",
        Statuses.WorkOrderStatus.OnWay => "blue",
        Statuses.WorkOrderStatus.Assigned => "teal",
        _ => "amber",
    };

    public IReadOnlyList<JobStep> Steps =>
    [
        new("Reported", Detail.Report.CreatedAt),
        new(Returned ? "Back from the crew" : "Crew chosen", Returned ? Step(Statuses.WorkOrderEventStep.Returned) : Detail.Order.CreatedAt),
        new("On the way", Step(Statuses.WorkOrderEventStep.OnWay)),
        new(Status switch { Statuses.WorkOrderStatus.SentBack => "Sent back", Statuses.WorkOrderStatus.Arrived => "On site", _ => "Working" },
            Status switch
            {
                Statuses.WorkOrderStatus.SentBack => Detail.LastSendBack?.At,
                Statuses.WorkOrderStatus.Arrived => Step(Statuses.WorkOrderEventStep.Arrived),
                _ => Step(Statuses.WorkOrderEventStep.InProgress),
            }),
        new("Check", Detail.SubmittedAt),
        new("Closed", Detail.ApprovedAt),
    ];

    private DateTime? Step(string step) => Detail.StepAt.TryGetValue(step, out var at) ? at : null;

    /// <summary>What happened, newest first: the steps and the crew's notes together.</summary>
    public IReadOnlyList<TaskHistoryLine> Past =>
        Detail.History.Concat(Detail.Notes.Select(n => new TaskHistoryLine(n.At, n.By, $"“{n.Text}”"))).OrderByDescending(l => l.At).ToList();

    /// <summary>"3:00 pm" today, "26 Dec, 9:47 pm" on another day.</summary>
    public string TimeOnly(DateTime at) => AmmanTime.Label(at, Now).Replace("today, ", "");
    public string Moment(DateTime at) { var text = TimeOnly(at); return char.ToUpperInvariant(text[0]) + text[1..]; }
}
