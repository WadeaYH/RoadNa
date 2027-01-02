using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>Volunteer work: people who wait for an answer and ads that still have free places. Residents' names are never used.</summary>
public sealed class VolunteersSource(IVolunteerBoardService volunteers, IVolunteerProfileService profiles) : IBriefingSource
{
    public const string HoursThisYear = "Hours this year";

    public string Key => BriefingSections.Volunteers;

    public async Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now)
    {
        var board = await volunteers.GetManagerBoardAsync(municipalityId);
        if (board.Ads.Count == 0 && board.Offers.Count == 0 && board.Past.Total == 0 && board.Answered.Total == 0) return BriefingFigures.None(BriefingSections.Volunteers);

        var open = board.Ads.Where(a => a.Ad.Open).OrderBy(a => a.Ad.StartsAt).ToList();
        var applications = open.SelectMany(a => a.Applicants).Where(p => p.Status == Statuses.VolunteerApplicationStatus.Pending && p.Thing is null)   // who came with a thing is counted by the thing
            .Select(p => StepKey.Of(StepKey.Application, p.Id)).ToList();
        var pending = applications.Count;
        var offers = board.Offers.Where(o => o.Status == Statuses.VolunteerOfferStatus.New).ToList();
        var offerKeys = offers.Select(o => StepKey.Of(StepKey.Offer, o.Id)).ToList();
        var facts = new List<BriefingFact>();
        if (pending > 0) facts.Add(new("V1", BriefingLevel.Watch, $"{Say.Count(pending, "volunteer application waits", "volunteer applications wait")} for an answer.", $"Answer {Say.Count(pending, "volunteer application", "volunteer applications")}", applications));
        if (offers.Count > 0)
            facts.Add(new("V2", BriefingLevel.Watch, $"{Say.Count(offers.Count, "offer of free help waits", "offers of free help wait")} for an answer, the oldest for {Say.Ago(now - offers.Min(o => o.SentAt))}.",
                $"Answer {Say.Count(offers.Count, "offer of free help", "offers of free help")}", offerKeys));
        if (open.FirstOrDefault() is { } next)
        {
            var hurry = !next.Ad.Full && next.Ad.StartsAt < now.AddDays(3);
            facts.Add(new("V3", hurry ? BriefingLevel.Watch : BriefingLevel.Info,
                $"{Say.Count(open.Count, "ad is", "ads are")} open. The next one, {Say.Title(next.Ad.Title)}, starts on {Say.Date(next.Ad.StartsAt)} with {next.Ad.Filled} of {next.Ad.Spots} places filled."));
        }
        else facts.Add(new("V3", BriefingLevel.Info, "No volunteer ad is open."));
        var free = await profiles.CountFreeThisWeekendAsync(municipalityId);
        if (free > 0) facts.Add(new("V5", BriefingLevel.Info, $"{Say.Count(free, "volunteer is", "volunteers are")} free this weekend."));
        if (board.HelpHours > 0) facts.Add(new("V4", BriefingLevel.Good, $"Volunteers gave {board.HelpHours:0.#} hours to the city this year."));

        List<BriefingMetric> metrics =
        [
            new("Waiting for an answer", (pending + offers.Count).ToString(), pending + offers.Count > 0 ? BriefingLevel.Watch : BriefingLevel.Good, Better: BriefingMetric.Lower),
            new("Open ads", open.Count.ToString()),
            new(HoursThisYear, board.HelpHours.ToString("0.#")),
        ];
        // A number of its own as well, because the AI chooses which facts it writes about. The card shows the first three; the hours stand on the page itself too.
        if (free > 0) metrics.Insert(2, new("Free this weekend", free.ToString()));
        return new(BriefingSections.Volunteers, facts, metrics,
            open.Count == 0 ? "" : "Places filled in open ads",
            open.Take(5).Select(a => new BriefingBar(a.Ad.Title, Say.Percent(a.Ad.Filled, a.Ad.Spots), $"{a.Ad.Filled} of {a.Ad.Spots}")).ToList())
        { Steps = applications.Concat(offerKeys).ToDictionary(k => k, _ => (string?)null) };
    }
}
