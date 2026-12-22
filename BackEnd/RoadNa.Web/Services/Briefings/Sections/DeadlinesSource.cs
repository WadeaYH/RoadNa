using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>Deadlines: late jobs, jobs due within a day, work that came back, and the on-time rate.</summary>
public sealed class DeadlinesSource(
    IOverviewRepository overview, IFigureRepository figures, IReportRepository reports, ITrendService trends,
    IRepository<Escalation> escalations, IRepository<EscalationDecision> decisions) : IBriefingSource
{
    public string Key => BriefingSections.Deadlines;

    public async Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now)
    {
        var jobs = await overview.ListOpenOrdersAsync();                       // the deadline that comes first is first
        var (total, onTime) = await figures.CountApprovedOnTimeAsync(now.AddDays(-30));
        if (jobs.Count == 0 && total == 0) return BriefingFigures.None(BriefingSections.Deadlines);

        var late = jobs.Where(j => j.DueAt < now).ToList();
        var soon = jobs.Where(j => j.DueAt >= now && j.DueAt < now.AddHours(24)).ToList();
        var escalated = await EscalatedAsync(jobs);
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
                $"The job that is late the longest is {worst.Reference} {Say.Title(worst.Title)}{(worst.Area is null ? "" : $" in {worst.Area}")}: {Say.Ago(now - worst.DueAt)} late, {State(worst)}{(!Finished(worst) && escalated.GetValueOrDefault(worst.WorkOrderId) == true ? ", and it waits for the manager's decision" : "")}.",
                LateStep(worst, escalated).Title, [LateStep(worst, escalated).Key]));
        // Finished work that only waits for a decision is the quickest late job to close.
        var toCheck = late.Where(j => j.Status == Statuses.WorkOrderStatus.Checking).ToList();
        if (toCheck.FirstOrDefault() is { } ready && ready != late[0])
            facts.Add(new("D6", BriefingLevel.Urgent,
                $"{Say.Count(toCheck.Count, "late job is", "late jobs are")} finished by the crew and only waiting for the supervisor's check, first {ready.Reference} {Say.Title(ready.Title)}.",
                CheckStep(ready).Title, [CheckStep(ready).Key]));
        if (soon.FirstOrDefault() is { } next)
            facts.Add(new("D3", BriefingLevel.Watch,
                $"{Say.Count(soon.Count, "job is", "jobs are")} due in the next 24 hours, first {next.Reference} {Say.Title(next.Title)}, {State(next)}.",
                Finished(next) ? CheckStep(next).Title : $"Ask {next.Team} if {next.Reference} will be ready in time",
                [Finished(next) ? CheckStep(next).Key : StepKey.Of(StepKey.Ask, next.Reference)]));
        var redo = jobs.Count(j => j.ReworkCount > 0);
        if (redo > 0) facts.Add(new("D4", BriefingLevel.Watch, $"{Say.Count(redo, "open job was", "open jobs were")} sent back to the crew to be done again."));
        var back = (await trends.GetAsync()).CameBack;
        if (back.Enough)
            facts.Add(new("D7", back.Week.Difference > 1 ? BriefingLevel.Watch : BriefingLevel.Info,
                $"{Say.Count(back.Week.ThisWeek, "repair", "repairs")} came back in the last 7 days, sent back by the supervisor or reopened by the resident. Last week by the same time it was {back.Week.LastWeek}."));
        if (total > 0)
            facts.Add(new("D5", total >= 5 && onTime * 5 < total * 4 ? BriefingLevel.Watch : BriefingLevel.Info,
                $"{Say.Count(total, "job was", "jobs were")} approved in the last 30 days, {onTime} of them on time."));

        var longest = late.Count == 0 ? 1 : (now - late[0].DueAt).TotalHours;
        return new(BriefingSections.Deadlines, facts,
            [
                new("Late now", late.Count.ToString(), late.Count > 0 ? BriefingLevel.Urgent : BriefingLevel.Good, Better: BriefingMetric.Lower),
                new("Due in 24 hours", soon.Count.ToString(), soon.Count > 0 ? BriefingLevel.Watch : BriefingLevel.Info),
                new("On time, 30 days", total == 0 ? "-" : $"{onTime} of {total}", Number: total == 0 ? null : (decimal)onTime / total, Better: BriefingMetric.Higher),
            ],
            "How late each job is",
            late.Take(5).Select(j => new BriefingBar(j.Reference, Math.Max(4, (int)(100 * (now - j.DueAt).TotalHours / longest)), Say.Ago(now - j.DueAt), BriefingLevel.Urgent)).ToList())
        { Steps = await StepsAsync(jobs, escalated, now) };
    }

    private static bool Finished(OrderRow job) => job.Status == Statuses.WorkOrderStatus.Checking;

    private static (string Title, string Key) CheckStep(OrderRow job) =>
        ($"Check the finished work on {job.Reference} and approve it or send it back", StepKey.Of(StepKey.Check, job.Reference));

    // What can be done about a late job depends on where it is: finished, already with the manager, or with the crew.
    private static (string Title, string Key) LateStep(OrderRow job, Dictionary<int, bool> escalated) =>
        Finished(job) ? CheckStep(job)
        : !escalated.TryGetValue(job.WorkOrderId, out var waits) ? ($"Finish {job.Reference}, or escalate it to the manager", StepKey.Of(StepKey.Late, job.Reference))
        : waits ? ($"Get the manager's decision on {job.Reference}", StepKey.Of(StepKey.Decision, job.Reference))
        : ($"Finish {job.Reference}", StepKey.Of(StepKey.Finish, job.Reference));

    /// <summary>The jobs that were escalated: true while the manager has not decided yet.</summary>
    private async Task<Dictionary<int, bool>> EscalatedAsync(List<OrderRow> jobs)
    {
        var ids = jobs.Select(j => j.WorkOrderId).ToList();
        var raised = await escalations.ListAsync(e => ids.Contains(e.WorkOrderId));
        var raisedIds = raised.Select(e => e.Id).ToList();
        var decided = (await decisions.ListAsync(d => raisedIds.Contains(d.EscalationId))).Select(d => d.EscalationId).ToHashSet();
        return raised.GroupBy(e => e.WorkOrderId).ToDictionary(g => g.Key, g => g.Any(e => !decided.Contains(e.Id)));
    }

    private async Task<Dictionary<string, string?>> StepsAsync(List<OrderRow> jobs, Dictionary<int, bool> escalated, DateTime now)
    {
        const string handedIn = "The crew finished it. Now it waits for a check.", moved = "It has a new deadline.";
        var steps = new Dictionary<string, string?>();
        // A job the crew gave back has no crew, but the repair is still not done.
        foreach (var r in (await reports.ListByStageAsync(Statuses.ReportStage.Waiting)).Concat(await reports.ListByStageAsync(Statuses.ReportStage.Review)))
            foreach (var kind in new[] { StepKey.Late, StepKey.Finish, StepKey.Ask }) steps[StepKey.Of(kind, r.Reference)] = null;
        foreach (var job in jobs)
        {
            var done = Finished(job);
            var known = escalated.TryGetValue(job.WorkOrderId, out var waits);
            steps[StepKey.Of(StepKey.Check, job.Reference)] = done ? null : "It is sent back to the crew.";
            steps[StepKey.Of(StepKey.Finish, job.Reference)] = done ? handedIn : job.DueAt >= now ? moved : null;
            steps[StepKey.Of(StepKey.Late, job.Reference)] = done ? handedIn : job.DueAt >= now ? moved : known ? "It is escalated to the manager." : null;
            steps[StepKey.Of(StepKey.Decision, job.Reference)] = waits ? null : "The manager decided.";
            steps[StepKey.Of(StepKey.Ask, job.Reference)] = done ? handedIn : job.DueAt >= now.AddHours(24) ? moved : null;
        }
        return steps;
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
