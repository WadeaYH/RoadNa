using System.Globalization;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>
/// Dashboard: what is open, who waits longest, this week against last week, what the crews finished yesterday, and the ratings.
/// The trends come from the same service as the dashboard's own cards, so the text and the cards count the same way.
/// </summary>
public sealed class OperationsSource(IDashboardService dashboard, IReportRepository reports, ITrendService trends) : IBriefingSource
{
    public string Key => BriefingSections.Operations;

    public async Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now)
    {
        if (!await reports.AnyAsync(r => r.MunicipalityId == municipalityId)) return BriefingFigures.None(BriefingSections.Operations);

        var f = await dashboard.GetFiguresAsync();
        var open = f.ToReview + f.Waiting + f.InProgress + f.ToCheck;
        var t = await trends.GetAsync();
        var facts = new List<BriefingFact>
        {
            new("O1", BriefingLevel.Info, open == 0 ? "No report is open." :
                $"{Say.Count(open, "report is", "reports are")} open: {f.ToReview} not reviewed yet, {f.Waiting} reviewed but without a crew, {f.InProgress} with a crew, {f.ToCheck} finished by the crew and waiting for the supervisor's check."),
        };

        var unassigned = (await reports.ListByStageAsync(Statuses.ReportStage.Review)).Concat(await reports.ListByStageAsync(Statuses.ReportStage.Waiting)).ToList();
        var steps = new Dictionary<string, string?>();
        foreach (var r in unassigned)
        {
            var review = r.Stage == Statuses.ReportStage.Review;
            steps[StepKey.Of(StepKey.Review, r.Reference)] = review ? null : "It is reviewed. Now it needs a crew.";
            if (!review) steps[StepKey.Of(StepKey.FindCrew, r.Reference)] = null;
        }
        if (Oldest(unassigned) is { } wait) facts.Add(WaitFact(wait, now));

        // Written before the shift, so it tells what the crews finished yesterday, not who is out now.
        var crews = await trends.ListCrewsYesterdayAsync();
        if (crews.Count == 0)
        {
            facts.Add(new("O3", BriefingLevel.Watch, "The city has no crew yet.", "Set up the first crew", [StepKey.Of(StepKey.FirstCrew, municipalityId)]));
            steps[StepKey.Of(StepKey.FirstCrew, municipalityId)] = null;
        }
        else facts.Add(new("O3", BriefingLevel.Info, YesterdayText(crews)));

        facts.Add(new("O4", t.Received.ThisWeek > t.Fixed.ThisWeek + 2 ? BriefingLevel.Watch : BriefingLevel.Info,
            $"In the last 7 days, today included, {Say.Count(t.Received.ThisWeek, "report", "reports")} arrived{(Against(t.Received) is { Length: > 0 } more ? more + "," : "")} and {Say.Count(t.Fixed.ThisWeek, "report was", "reports were")} fixed{Against(t.Fixed)}."));
        // Too few ratings say nothing about the work, so the text does not get them.
        var stars = t.Ratings.Enough ? t.Ratings.Average!.Value.ToString("0.0", CultureInfo.InvariantCulture) : null;
        if (stars is not null)
            facts.Add(new("O5", t.Ratings.Average >= 4 ? BriefingLevel.Good : t.Ratings.Average < 3 ? BriefingLevel.Watch : BriefingLevel.Info,
                $"Residents gave {stars} of 5 stars on average in the last 30 days, from {t.Ratings.Count} ratings."));

        return new(BriefingSections.Operations, facts,
            [
                new("Late jobs", f.OverdueJobs.ToString(), f.OverdueJobs > 0 ? BriefingLevel.Urgent : BriefingLevel.Good, Better: BriefingMetric.Lower),
                new("Waiting for a crew", f.Waiting.ToString(), f.Waiting > 0 ? BriefingLevel.Watch : BriefingLevel.Good, Better: BriefingMetric.Lower),
                stars is not null
                    ? new("Resident rating", stars, Better: BriefingMetric.Higher)
                    : new("Fixed in 7 days", t.Fixed.ThisWeek.ToString(), Better: BriefingMetric.Higher),
            ],
            "", [])      // no bars: the card under it on the dashboard shows where the open reports are
        { Steps = steps };
    }

    /// <summary>", 12% more than last week by the same time". Empty when last week had too few to compare.</summary>
    private static string Against(WeekChange w) => w.Percent switch
    {
        null => "",
        0 => ", about as many as last week by the same time",
        int p => $", {Math.Abs(p)}% {(p > 0 ? "more" : "fewer")} than last week by the same time",
    };

    private static string YesterdayText(IReadOnlyList<CrewDone> crews)
    {
        var worked = crews.Where(c => c.Done > 0).ToList();
        if (worked.Count == 0) return crews.Count == 1 ? $"{crews[0].Name}, the city's only crew, finished no job yesterday." : $"None of the {crews.Count} crews finished a job yesterday.";
        var rest = crews.Count - worked.Count;
        return $"Yesterday the crews finished {Say.Count(worked.Sum(c => c.Done), "job", "jobs")}: {string.Join(", ", worked.Take(6).Select(c => $"{c.Name} ({c.Done})"))}."
            + (rest == 0 ? "" : $" {Say.Count(rest, "other crew", "other crews")} finished none.");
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
            review ? $"Get {r.Reference} reviewed" : $"Find a crew for {r.Reference}",
            [StepKey.Of(review ? StepKey.Review : StepKey.FindCrew, r.Reference)]);
    }
}
