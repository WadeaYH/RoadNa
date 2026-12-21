using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>Work orders: late jobs, jobs due within a day, work that was sent back, and the on-time rate.</summary>
public sealed class DeadlinesSource(IOverviewRepository overview, IFigureRepository figures) : IBriefingSource
{
    public async Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now)
    {
        var jobs = await overview.ListOpenOrdersAsync();                       // the deadline that comes first is first
        var (total, onTime) = await figures.CountApprovedOnTimeAsync(now.AddDays(-30));
        if (jobs.Count == 0 && total == 0) return BriefingFigures.None(BriefingSections.Deadlines);

        var late = jobs.Where(j => j.DueAt < now).ToList();
        var soon = jobs.Where(j => j.DueAt >= now && j.DueAt < now.AddHours(24)).ToList();
        var facts = new List<BriefingFact>
        {
            jobs.Count == 0 ? new("D1", BriefingLevel.Good, "No job is open right now.")
            : late.Count == 0 ? new("D1", BriefingLevel.Good, $"None of the {Say.Count(jobs.Count, "open job", "open jobs")} is late.")
            : new("D1", BriefingLevel.Urgent, late.Count == jobs.Count
                ? (jobs.Count == 1 ? "The only open job is past its deadline." : $"All {jobs.Count} open jobs are past the deadline.")
                : $"{late.Count} of {Say.Count(jobs.Count, "open job is", "open jobs are")} past the deadline."),
        };
        if (late.FirstOrDefault() is { } worst)
            facts.Add(new("D2", BriefingLevel.Urgent,
                $"The job that is late the longest is {worst.Reference} {Say.Title(worst.Title)}{(worst.Area is null ? "" : $" in {worst.Area}")}: {Say.Ago(now - worst.DueAt)} late, {State(worst)}.",
                worst.Status == Statuses.WorkOrderStatus.Checking ? $"Check the finished work on {worst.Reference} and approve it or send it back" : $"Finish {worst.Reference}, or escalate it to the manager"));
        // Finished work that only waits for a decision is the quickest late job to close.
        var toCheck = late.Where(j => j.Status == Statuses.WorkOrderStatus.Checking).ToList();
        if (toCheck.FirstOrDefault() is { } ready && ready != late[0])
            facts.Add(new("D6", BriefingLevel.Urgent,
                $"{Say.Count(toCheck.Count, "late job is", "late jobs are")} finished by the crew and only waiting for the supervisor's check, first {ready.Reference} {Say.Title(ready.Title)}.",
                $"Check the finished work on {ready.Reference} and approve it or send it back"));
        if (soon.FirstOrDefault() is { } next)
            facts.Add(new("D3", BriefingLevel.Watch,
                $"{Say.Count(soon.Count, "job is", "jobs are")} due in the next 24 hours, first {next.Reference} {Say.Title(next.Title)}, {State(next)}.", $"Ask {next.Team} if {next.Reference} will be ready in time"));
        var redo = jobs.Count(j => j.ReworkCount > 0);
        if (redo > 0) facts.Add(new("D4", BriefingLevel.Watch, $"{Say.Count(redo, "open job was", "open jobs were")} sent back to the crew to be done again."));
        if (total > 0)
            facts.Add(new("D5", total >= 5 && onTime * 5 < total * 4 ? BriefingLevel.Watch : BriefingLevel.Info,
                $"{Say.Count(total, "job was", "jobs were")} approved in the last 30 days, {onTime} of them on time."));

        var longest = late.Count == 0 ? 1 : (now - late[0].DueAt).TotalHours;
        return new(BriefingSections.Deadlines, facts,
            [
                new("Late now", late.Count.ToString(), late.Count > 0 ? BriefingLevel.Urgent : BriefingLevel.Good),
                new("Due in 24 hours", soon.Count.ToString(), soon.Count > 0 ? BriefingLevel.Watch : BriefingLevel.Info),
                new("On time, 30 days", total == 0 ? "-" : $"{onTime} of {total}"),
            ],
            "How late each job is",
            late.Take(5).Select(j => new BriefingBar(j.Reference, Math.Max(4, (int)(100 * (now - j.DueAt).TotalHours / longest)), Say.Ago(now - j.DueAt), BriefingLevel.Urgent)).ToList());
    }

    private static string State(OrderRow job) => job.Status switch
    {
        Statuses.WorkOrderStatus.Checking => $"finished by {job.Team} and waiting for the supervisor's check",
        Statuses.WorkOrderStatus.Assigned => $"already assigned to {job.Team}, who have not started",
        Statuses.WorkOrderStatus.SentBack => $"sent back to {job.Team} to be done again",
        Statuses.WorkOrderStatus.Returned => $"returned by {job.Team}",
        _ => $"{job.Team} are working on it",
    };
}
