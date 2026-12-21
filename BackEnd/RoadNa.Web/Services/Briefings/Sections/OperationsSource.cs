using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>Dashboard: what is open, who waits longest, free crews, the week's flow and the ratings.</summary>
public sealed class OperationsSource(IDashboardService dashboard, IReportRepository reports, IOverviewRepository overview, IFigureRepository figures) : IBriefingSource
{
    public async Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now)
    {
        if (!await reports.AnyAsync(r => r.MunicipalityId == municipalityId)) return BriefingFigures.None(BriefingSections.Operations);

        var f = await dashboard.GetFiguresAsync();
        var open = f.ToReview + f.Waiting + f.InProgress + f.ToCheck;
        var week = now.AddDays(-7);
        var arrived = await overview.CountReceivedSinceAsync(week);
        var closed = await figures.CountClosedSinceAsync(week);
        var ratings = await overview.GetRatingSummaryAsync(now.AddDays(-30));
        var facts = new List<BriefingFact>
        {
            new("O1", BriefingLevel.Info, open == 0 ? "No report is open." :
                $"{Say.Count(open, "report is", "reports are")} open: {f.ToReview} not reviewed yet, {f.Waiting} reviewed but without a crew, {f.InProgress} with a crew, {f.ToCheck} finished by the crew and waiting for the supervisor's check."),
        };

        var unassigned = (await reports.ListByStageAsync(Statuses.ReportStage.Review)).Concat(await reports.ListByStageAsync(Statuses.ReportStage.Waiting)).ToList();
        if (Oldest(unassigned) is { } wait) facts.Add(WaitFact(wait, now));

        var teams = f.TeamsFree + f.TeamsBusy;
        facts.Add(teams == 0
            ? new("O3", BriefingLevel.Watch, "The city has no crew yet.", "Set up the first crew")
            : f.TeamsFree == 0
                ? new("O3", BriefingLevel.Watch, teams == 1 ? "The city's only crew is busy, so no crew is free." : $"All {teams} crews are busy, so no crew is free.")
                : new("O3", BriefingLevel.Good, $"{f.TeamsFree} of {Say.Count(teams, "crew is", "crews are")} free."));
        facts.Add(new("O4", arrived > closed + 2 ? BriefingLevel.Watch : BriefingLevel.Info,
            $"In the last 7 days {Say.Count(arrived, "report", "reports")} arrived and {Say.Count(closed, "report was", "reports were")} closed."));
        if (ratings.Count > 0)
            facts.Add(new("O5", ratings.Average >= 4 ? BriefingLevel.Good : ratings.Average < 3 ? BriefingLevel.Watch : BriefingLevel.Info,
                FormattableString.Invariant($"Residents gave {ratings.Average:0.0} of 5 stars on average in the last 30 days, from {Say.Count(ratings.Count, "rating", "ratings")}.")));

        BriefingBar Bar(string label, int n, string level = BriefingLevel.Info) => new(label, Say.Percent(n, open), n.ToString(), level);
        return new(BriefingSections.Operations, facts,
            [
                new("Open reports", open.ToString()),
                new("Crews free", $"{f.TeamsFree} of {teams}", f.TeamsFree == 0 ? BriefingLevel.Watch : BriefingLevel.Good),
                new("Closed in 7 days", closed.ToString()),
            ],
            "Where the open reports are",
            open == 0 ? [] : [Bar("Not reviewed", f.ToReview), Bar("Needs a crew", f.Waiting), Bar("With a crew", f.InProgress), Bar("Being checked", f.ToCheck)]);
    }

    // The most serious first, then the one that has waited longest.
    private static Report? Oldest(List<Report> waiting) =>
        waiting.OrderByDescending(r => Array.IndexOf(Statuses.ReportPriority.All, r.Priority)).ThenBy(r => r.CreatedAt).FirstOrDefault();

    private static BriefingFact WaitFact(Report r, DateTime now)
    {
        var waited = now - r.CreatedAt;
        var serious = r.Priority is Statuses.ReportPriority.Critical or Statuses.ReportPriority.High;
        var level = serious && waited.TotalDays >= 1 || waited.TotalDays >= 7 ? BriefingLevel.Urgent : waited.TotalDays >= 2 ? BriefingLevel.Watch : BriefingLevel.Info;
        var review = r.Stage == Statuses.ReportStage.Review;
        return new("O2", level,
            $"The {r.Priority} priority report {r.Reference} {Say.Title(r.Title)} arrived {Say.Ago(waited)} ago and {(review ? "is still not reviewed" : "is reviewed but still has no crew")}.",
            review ? $"Get {r.Reference} reviewed" : $"Find a crew for {r.Reference}");
    }
}
