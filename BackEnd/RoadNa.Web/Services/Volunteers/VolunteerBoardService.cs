using System.Globalization;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>A volunteer ad as a screen shows it: the city that posted it and how many places are taken.</summary>
public sealed record AdCard(int Id, string Code, string City, string CityCode, int CityId, string Kind, string Title, string? Details, string Place,
    DateTime StartsAt, DateTime? EndsAt, int Spots, int Filled, bool Closed, DateTime Now, string? PhotoUrl = null)
{
    public bool Full => Filled >= Spots;
    public bool Open => !Closed && (EndsAt ?? StartsAt) >= Now;
    /// <summary>"Sat 21 Nov, 8:00 am to 12:00 pm" in Jordan time.</summary>
    public string When => VolunteerText.When(StartsAt, EndsAt);
}

public sealed record ApplicantCard(int Id, string Name, bool FromOtherCity, string? Note, string Status, decimal? Hours, string? Items)
{
    public int UserId { get; init; }
    /// <summary>How the city's invitation stands (see <see cref="InviteRules.State(VolunteerApplication, VolunteerAd, DateTime)"/>), or null when there is none to speak of.</summary>
    public string? Invite { get; init; }
    /// <summary>The manager may invite them once more.</summary>
    public bool InviteAgain { get; init; }
    /// <summary>They answered with a thing: "new" when the city can use it, "checking" while RoadNa AI still looks at it, "accepted" when it is used here.</summary>
    public string? Thing { get; init; }
}
/// <summary><see cref="FreeAgain"/>: so many places are free on an ad that was full before. Nobody is invited because of it, the manager decides.</summary>
public sealed record ManagerAd(AdCard Ad, List<ApplicantCard> Applicants, string? Report, int FreeAgain = 0);
public sealed record OfferCard(int Id, string From, string Area, string Kind, string What, IReadOnlyList<string> Times, string Status, string? Reason, string? LinkedTo, DateTime SentAt,
    bool Received, decimal? Hours, string? Items, IReadOnlyList<FreeTime> FreeTimes, VolunteerThing? Thing, string? Shows = null)
{
    /// <summary>The city asked this person for a report: "waiting", "yes", "no" or "late" (no answer in time). Null for an offer the resident made.</summary>
    public string? Ask { get; init; }
    /// <summary>It answers an invitation to this ad, so it stands there and not among the new offers.</summary>
    public int? ForAdId { get; init; }
}
public sealed record PolicyCard(int Version, string Body, string? Changes, DateTime PublishedAt)
{
    public string Published => AmmanTime.ToLocal(PublishedAt).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
}

/// <summary>The pages and filters of the manager's screen, as they are in its address.</summary>
public sealed record VolunteerPages(int Past = 1, int Answered = 1, int Volunteers = 1, string? Kind = null, string? Day = null, DateOnly? Date = null);

/// <summary>
/// What the manager's volunteer screen shows. <see cref="Ads"/> and <see cref="Offers"/> are all that still need something;
/// finished ads, answered offers and volunteers come one page at a time. <see cref="Policy"/> is null for the super admin (every city has its own).
/// </summary>
public sealed record ManagerBoard(string CityName, List<ManagerAd> Ads, Paged<ManagerAd> Past, List<OfferCard> Offers, Paged<OfferCard> Answered,
    Paged<VolunteerCard> Volunteers, int VolunteersAll, int VolunteersReady, PolicyCard? Policy,
    int HelpPeople, decimal HelpHours, int HelpJobs, List<ReportChoice> OpenReports)
{
    /// <summary>Hours given in each month of this year, January first.</summary>
    public IReadOnlyList<decimal> HoursByMonth { get; init; } = new decimal[12];
}

/// <summary><see cref="WithThing"/>: the answer was a thing. Until the city says yes, only the thing is shown.</summary>
public sealed record MyApplication(int Id, int AdId, string Title, string Kind, string City, string Place, DateTime StartsAt, string Status, string? Given, bool WithThing = false)
{
    public string When => VolunteerText.When(StartsAt, null);
}
/// <summary>
/// <see cref="FreeTimes"/> are the saved times, to change the offer; <see cref="Times"/> are the words, also of offers from before the calendar.
/// <see cref="ForAd"/>: it answers the city's question for this ad, or is used for it.
/// </summary>
public sealed record MyOffer(int Id, string Kind, string What, IReadOnlyList<string> Times, string Status, string? Reason, string? Given, bool Received,
    IReadOnlyList<FreeTimeCard> FreeTimes, VolunteerThing? Thing, ThingCheckCard? Check = null, AdCard? ForAd = null);
/// <summary>One question of the city for one report. <see cref="State"/>: "waiting", "yes", "no" or "late" (it ended without an answer).</summary>
public sealed record MyAsk(int Id, string Title, string? Area, string What, IReadOnlyList<string> Times, string State, string? Given);
/// <summary>A checked thing of mine that fits an ad.</summary>
public sealed record MyThing(int OfferId, string Name, string? PhotoUrl);
/// <summary>
/// The city invited me to one of its ads. <see cref="State"/>: "waiting", "no", "over" or "full" (see <see cref="InviteRules"/>). <see cref="Free"/> is the number of places now.
/// <see cref="Things"/> are mine that fit, for an ad that asks for things. <see cref="News"/>: it ended a short time ago, so one quiet line says so.
/// </summary>
public sealed record MyInvite(int Id, AdCard Ad, string State, int Free, List<MyThing> Things, bool News);
public sealed record CityChoice(int Id, string Name);

/// <summary>What a resident's volunteer screen shows.</summary>
public sealed record ResidentBoard(string Name, string CityName, int? CityId, PolicyCard? Policy, int? SignedVersion, DateTime? SignedOn, bool Available,
    List<AdCard> Ads, List<MyApplication> Applications, List<MyOffer> Offers,
    VolunteerProfile? Profile, List<CityChoice> Cities)
{
    /// <summary>What the city asked this person, the newest first. The ones that wait stand on top of the page.</summary>
    public IReadOnlyList<MyAsk> Asks { get; init; } = [];
    /// <summary>The ads this person was invited to, the soonest first. One that was taken back is not here.</summary>
    public IReadOnlyList<MyInvite> Invites { get; init; } = [];
    /// <summary>"My days": every saved time, also one that is over, so it can be removed.</summary>
    public IReadOnlyList<FreeTimeCard> Times { get; init; } = [];
    /// <summary>Keeps the unfinished form of one person apart from that of another one on the same computer.</summary>
    public int UserId { get; init; }
    /// <summary>The date in Jordan: the calendar starts here, whatever the clock of the computer says.</summary>
    public DateOnly Today { get; init; }
    /// <summary>Up to three open ads for "My days", the best first. Empty for somebody who has not said when they are free.</summary>
    public IReadOnlyList<FittingAd> Fitting { get; init; } = [];
    public bool SignedCurrent => Policy is not null && SignedVersion == Policy.Version;

    /// <summary>The ad to show on other pages: one with free places, the resident's own city first.</summary>
    public int OpenAds => Ads.Count(a => !a.Full);
    public AdCard? FirstOpenAd => Ads.Where(a => !a.Full).OrderByDescending(a => a.CityId == CityId).FirstOrDefault();
}

/// <summary>An open ad beside the resident's own days. <see cref="Helps"/>: what they can do helps with it.</summary>
public sealed record FittingAd(int AdId, FreeThen When, bool Helps);

internal static class VolunteerText
{
    public static string When(DateTime startsAt, DateTime? endsAt)
    {
        var from = AmmanTime.ToLocal(startsAt);
        var text = $"{from.ToString("ddd d MMM", CultureInfo.InvariantCulture)}, {Clock(from)}";
        if (endsAt is not DateTime until) return text;
        var to = AmmanTime.ToLocal(until);
        return from.Date == to.Date ? $"{text} to {Clock(to)}" : $"{text} to {to.ToString("ddd d MMM", CultureInfo.InvariantCulture)}, {Clock(to)}";
    }

    private static string Clock(DateTime local) => local.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant();
}

/// <summary>Reads the volunteer screens: one call per screen, built from the ad, application, offer and policy tables.</summary>
public interface IVolunteerBoardService
{
    /// <summary>For the manager's screen. A city manager sees their own city's ads; staff of no city (the super admin) see every ad.</summary>
    Task<ManagerBoard> GetManagerBoardAsync(int? municipalityId, VolunteerPages? pages = null);
    /// <summary>For the report pickers: at most 20 open reports of the city, newest first. One letter does not search yet.</summary>
    Task<List<ReportChoice>> SearchReportsAsync(int? municipalityId, string? q);
    Task<ResidentBoard?> GetResidentBoardAsync(int userId);
}

public sealed class VolunteerBoardService(
    IVolunteerRepository ads,
    IVolunteerProfileService profiles,
    IThingCheckRepository checks,
    IVolunteerFitRepository fits,
    IAdMatchService matches,
    IRepository<VolunteerApplication> applications,
    IRepository<VolunteerOffer> offers,
    IRepository<VolunteerPolicy> policies,
    IRepository<VolunteerSignature> signatures,
    IRepository<Municipality> cities,
    IRepository<Area> areas,
    IRepository<AppUser> users,
    TimeProvider clock) : IVolunteerBoardService
{
    private const int ReportChoices = 20;

    public Task<List<ReportChoice>> SearchReportsAsync(int? municipalityId, string? q)
    {
        var words = PagedQuery.Words(q);
        return ads.SearchOpenReportsAsync(municipalityId, words is { Length: >= 2 } ? words : null, ReportChoices);
    }

    public async Task<ManagerBoard> GetManagerBoardAsync(int? municipalityId, VolunteerPages? pages = null)
    {
        pages ??= new VolunteerPages();
        var now = clock.GetUtcNow().UtcDateTime;
        var cityList = await cities.ListAsync();
        var cityName = municipalityId is int id ? cityList.FirstOrDefault(c => c.Id == id)?.Name ?? "Your city" : "Every city";

        var current = await ads.ListCurrentAsync(municipalityId, now);
        var past = await ads.PagePastAsync(municipalityId, now, pages.Past, Paging.Cards);
        var shown = current.Concat(past.Items).DistinctBy(a => a.Id).ToList();
        var adIds = shown.Select(a => a.Id).ToList();
        var filled = await ads.ListFilledAsync(adIds);
        var applicants = (await ads.ListApplicantsAsync(adIds)).ToLookup(a => a.AdId);

        var waiting = await ads.ListOpenOffersAsync(now);
        var answered = await ads.PageAnsweredOffersAsync(now, pages.Answered, Paging.Rows);
        var offerRows = waiting.Concat(answered.Items).ToList();
        var openAsks = waiting.Select(o => o.Id).ToHashSet();
        // An offer can be linked to an ad that is on another page.
        var otherAds = offerRows.Select(o => o.AdId).OfType<int>().Except(adIds).ToList();
        var linkAds = otherAds.Count == 0 ? shown : shown.Concat(await ads.ListAsync(a => otherAds.Contains(a.Id))).ToList();

        var reportIds = shown.Select(a => a.ReportId).Concat(offerRows.Select(o => o.ReportId)).OfType<int>().Distinct().ToList();
        var reportLabels = (await ads.ListReportLabelsAsync(municipalityId, reportIds)).ToDictionary(r => r.Id, r => r.Label);
        // Things that answer an invitation: with the city already, still being checked, or in use for the ad.
        var checking = await ads.ListCheckingForAdsAsync(adIds);
        var adThings = offerRows.Where(o => o.AdId is not null && o.Kind == Statuses.VolunteerOfferKind.Resources).ToLookup(o => (o.AdId!.Value, o.UserId), o => o.Status);
        ApplicantCard Applicant(VolunteerAd a, ApplicantRow p)
        {
            var invite = InviteRules.State(p.Status, p.UserId, p.DecidedById, p.InvitedTimes, p.AppliedAt, a, now);
            return new ApplicantCard(p.Id, p.Name, p.MunicipalityId != a.MunicipalityId, p.Note, p.Status, p.HoursGiven, p.ItemsGiven)
            {
                UserId = p.UserId, Invite = invite, InviteAgain = InviteRules.Again(invite, p.InvitedTimes) && InviteRules.Invites(a, now) && filled.GetValueOrDefault(a.Id) < a.Spots,
                Thing = p.InvitedTimes == 0 ? null : checking[a.Id].Contains(p.UserId) ? Statuses.VolunteerOfferStatus.Checking : adThings[(a.Id, p.UserId)].FirstOrDefault(),
            };
        }
        ManagerAd Managed(VolunteerAd a)
        {
            var card = Card(a, cityList, filled, now);
            var rows = applicants[a.Id].ToList();
            // It was full when an invitation ended for that reason, or when those who had a place and left it would fill it.
            var left = rows.Count(p => p.Status == Statuses.VolunteerApplicationStatus.Withdrawn && p.DecidedAt is not null && InviteRules.State(p.Status, p.UserId, p.DecidedById, p.InvitedTimes, p.AppliedAt, a, now) != InviteRules.TakenBack);
            var wasFull = card.Filled + left >= a.Spots;
            return new(card, rows.Select(p => Applicant(a, p)).ToList(), a.ReportId is int r ? reportLabels.GetValueOrDefault(r) : null, card.Open && left > 0 && wasFull ? a.Spots - card.Filled : 0);
        }

        var offerTimes = await ads.ListOfferTimesAsync(offerRows.Select(o => o.Id).ToList());
        var things = await ads.ListThingsAsync(offerRows.Select(o => o.Id).ToList());
        var offerChecks = await checks.ListLatestAsync(things.Keys.ToList());
        var offerUsers = await UsersByIdAsync(offerRows.Select(o => o.UserId));
        var areaNames = (await areas.ListAsync()).ToDictionary(a => a.Id, a => a.Name);
        OfferCard Offer(VolunteerOffer o) => new(o.Id, offerUsers.GetValueOrDefault(o.UserId)?.FullName ?? "Resident", AreaOf(offerUsers.GetValueOrDefault(o.UserId), areaNames),
            o.Kind, o.What, OfferTimes(o, offerTimes, now), o.Status, o.DeclineReason, LinkText(o, linkAds, reportLabels), o.CreatedAt, o.ReceivedAt is not null, o.HoursGiven, o.ItemsGiven,
            offerTimes[o.Id].OrderBy(t => t.Id).ToList(), things.GetValueOrDefault(o.Id),
            offerChecks.GetValueOrDefault(o.Id) is { Result: Statuses.ThingCheckResult.Approved } yes ? yes.Shows ?? "" : null) { Ask = AskState(o, openAsks.Contains(o.Id)), ForAdId = o.Status == Statuses.VolunteerOfferStatus.New ? o.AdId : null };

        var policy = municipalityId is int cityId ? await CurrentPolicyAsync(cityId) : null;
        var kind = pages.Kind is "work" or "lend" ? pages.Kind : null;
        var volunteers = municipalityId is int c2 ? await profiles.PageForCityAsync(c2, kind, pages.Day, pages.Date, pages.Volunteers) : new Paged<VolunteerCard>([], 0, 1, Paging.Rows);
        var (all, ready) = municipalityId is int c4 ? await profiles.CountForCityAsync(c4) : (0, 0);

        var help = municipalityId is int c3 ? await ads.ListHelpAsync(c3, AmmanTime.Today(now).Year) : [];
        return new ManagerBoard(cityName, current.Select(Managed).ToList(), past.With(past.Items.Select(Managed).ToList()), waiting.Select(Offer).ToList(),
            answered.With(answered.Items.Select(Offer).ToList()), volunteers, all, ready, policy, help.Sum(h => h.People), help.Sum(h => h.Hours), help.Count,
            await SearchReportsAsync(municipalityId, null)) { HoursByMonth = Enumerable.Range(1, 12).Select(m => help.Where(h => h.Month == m).Sum(h => h.Hours)).ToList() };
    }

    public async Task<ResidentBoard?> GetResidentBoardAsync(int userId)
    {
        var user = await users.FindAsync(userId);
        if (user is null) return null;
        var now = clock.GetUtcNow().UtcDateTime;
        var cityList = await cities.ListAsync();
        var home = cityList.FirstOrDefault(c => c.Id == user.MunicipalityId);

        var openAds = await ads.ListOpenAsync(now);
        var mine = await applications.ListAsync(a => a.UserId == userId);
        // An ad I applied to stays in "my volunteering" even after it closes.
        var extraIds = mine.Select(a => a.AdId).Except(openAds.Select(a => a.Id)).ToList();
        var allAds = openAds.Concat(extraIds.Count == 0 ? [] : await ads.ListAsync(a => extraIds.Contains(a.Id))).ToList();
        var filled = await ads.ListFilledAsync(allAds.Select(a => a.Id).ToList());
        var cards = allAds.ToDictionary(a => a.Id, a => Card(a, cityList, filled, now));

        var all = await offers.ListAsync(o => o.UserId == userId && o.Status != Statuses.VolunteerOfferStatus.Withdrawn);
        var asked = all.Where(o => o.FromCity).OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).ToList();
        var offered = all.Except(asked).ToList();
        var offerTimes = await ads.ListOfferTimesAsync(offered.Select(o => o.Id).ToList());
        var adsById = allAds.ToDictionary(a => a.Id);
        var states = mine.ToDictionary(a => a.Id, a => adsById.TryGetValue(a.AdId, out var ad) ? InviteRules.State(a, ad, now) : null);
        var myApplications = mine.OrderByDescending(a => a.AppliedAt).Where(a => cards.ContainsKey(a.AdId) && states[a.Id] is null)
            .Select(a => new MyApplication(a.Id, a.AdId, cards[a.AdId].Title, cards[a.AdId].Kind, cards[a.AdId].City, cards[a.AdId].Place, cards[a.AdId].StartsAt, a.Status, HelpGiven.Text(a.HoursGiven, a.ItemsGiven),
                a.InvitedTimes > 0 && offered.Any(o => o.AdId == a.AdId && o.Status is Statuses.VolunteerOfferStatus.New or Statuses.VolunteerOfferStatus.Checking))).ToList();
        var invites = new List<MyInvite>();
        foreach (var a in mine.Where(a => states[a.Id] is InviteRules.Waiting or InviteRules.No or InviteRules.Ended or InviteRules.NoPlace))
        {
            var (ad, card) = (adsById[a.AdId], cards[a.AdId]);
            var state = states[a.Id] == InviteRules.Waiting && card.Full ? InviteRules.NoPlace : states[a.Id]!;
            var fitting = state == InviteRules.Waiting && ad.Kind == Statuses.VolunteerAdKind.Resources ? await matches.ListThingsForAsync(ad, userId) : [];
            invites.Add(new MyInvite(a.Id, card, state, Math.Max(0, card.Spots - card.Filled), fitting.Select(o => new MyThing(o.Id, ThingName(o), o.Thing!.Photos.FirstOrDefault()?.PhotoUrl)).ToList(),
                state is InviteRules.Ended or InviteRules.NoPlace && ad.StartsAt > now && a.AppliedAt.AddDays(2 * InviteRules.DaysToAnswer) > now));
        }
        var things = await ads.ListThingsAsync(offered.Select(o => o.Id).ToList());
        var today = AmmanTime.Today(now);
        // Only a thing that is not sent yet still needs its check on the screen.
        var openChecks = await checks.ListLatestAsync(offered.Where(o => o.Status == Statuses.VolunteerOfferStatus.Checking).Select(o => o.Id).ToList());
        var myOffers = offered.OrderByDescending(o => o.CreatedAt)
            .Select(o => new MyOffer(o.Id, o.Kind, o.What, OfferTimes(o, offerTimes, now), o.Status, o.DeclineReason, HelpGiven.Text(o.HoursGiven, o.ItemsGiven), o.ReceivedAt is not null,
                offerTimes[o.Id].OrderBy(t => t.Id).Select(t => FreeTimes.Card(t, today)).ToList(), things.GetValueOrDefault(o.Id),
                openChecks.TryGetValue(o.Id, out var check) && things.TryGetValue(o.Id, out var thing) ? ThingChecks.Card(check, o.What, thing, now) : null, o.AdId is int forAd && cards.TryGetValue(forAd, out var adCard) ? adCard : null)).ToList();

        var askReports = (await ads.ListReportLabelsAsync(user.MunicipalityId, asked.Select(o => o.ReportId!.Value).Distinct().ToList())).ToDictionary(r => r.Id);
        var askTimes = await ads.ListOfferTimesAsync(asked.Select(o => o.Id).ToList());
        var asks = new List<MyAsk>();
        foreach (var o in asked.Where(o => askReports.ContainsKey(o.ReportId!.Value)))   // a report of a city they moved away from is not theirs to see
            asks.Add(new MyAsk(o.Id, askReports[o.ReportId!.Value].Title, askReports[o.ReportId!.Value].Area, o.What, OfferTimes(o, askTimes, now),
                AskState(o, o.Status == Statuses.VolunteerOfferStatus.Asked && await ads.IsAskOpenAsync(o.Id, now))!, HelpGiven.Text(o.HoursGiven, o.ItemsGiven)));

        var policy = user.MunicipalityId is int cityId ? await CurrentPolicyAsync(cityId) : null;
        var (version, signedOn) = await LastSignatureAsync(userId);
        var profile = await profiles.GetAsync(userId);
        return new ResidentBoard(user.FullName, home?.Name ?? "your city", user.MunicipalityId, policy, version, signedOn, user.VolunteerAvailable,
            openAds.Select(a => cards[a.Id]).ToList(), myApplications, myOffers,
            profile,
            cityList.Where(c => c.Status == Statuses.MunicipalityStatus.Live || c.Id == user.MunicipalityId).OrderByDescending(c => c.Id == user.MunicipalityId).ThenBy(c => c.Name)
                .Select(c => new CityChoice(c.Id, c.Name)).ToList())
        { Times = (profile?.FreeTimes ?? []).OrderBy(t => t.Id).Select(t => FreeTimes.Card(t, today)).ToList(), Today = today, UserId = userId, Asks = asks, Invites = invites.OrderBy(i => i.Ad.StartsAt).ToList(),
            Fitting = await FittingAsync(user, profile, openAds.Where(a => !cards[a.Id].Full && !mine.Any(m => m.AdId == a.Id && m.Status != Statuses.VolunteerApplicationStatus.Withdrawn)).ToList(), now) };
    }

    /// <summary>Days first, then what they can do, then the cities they chose. An ad on another day can still be shown: hours and days stop nobody.</summary>
    private async Task<List<FittingAd>> FittingAsync(AppUser user, VolunteerProfile? profile, List<VolunteerAd> open, DateTime now)
    {
        var today = AmmanTime.Today(now);
        if (open.Count == 0 || profile is null || profile.FreeTimes.All(t => FreeTimes.Over(t, today))) return [];
        var words = FitWords.OfPerson(profile.Skills, user.FullName);
        var ids = open.Select(a => a.Id).ToList();
        var answers = words.Length == 0 ? [] : (await fits.ListAsync(f => ids.Contains(f.AdId) && f.Kind == Statuses.VolunteerFitKind.Person && f.Words == words && f.Model.EndsWith(FitWords.Rules))).ToDictionary(f => f.AdId, f => f.Answer);
        return open.Select(ad => (Ad: ad, Fit: new FittingAd(ad.Id, AdMatching.Compare(profile.FreeTimes, ad.StartsAt, ad.EndsAt, now).When,
                answers.TryGetValue(ad.Id, out var said) ? AdMatching.Useful(said) : FitWords.Share($"{ad.Title} {ad.Details}", words))))
            .OrderBy(x => x.Fit.When).ThenByDescending(x => x.Fit.Helps).ThenByDescending(x => Chosen(x.Ad)).ThenBy(x => x.Ad.StartsAt).Take(3).Select(x => x.Fit).ToList();
        bool Chosen(VolunteerAd a) => profile.Cities.Any(c => c.MunicipalityId == a.MunicipalityId);
    }

    private static string? AskState(VolunteerOffer o, bool open) => !o.FromCity ? null : o.Status switch
    {
        Statuses.VolunteerOfferStatus.Asked => open ? "waiting" : "late",
        Statuses.VolunteerOfferStatus.Accepted => "yes",
        _ => "no",
    };

    // An offer keeps showing its times after they are over; an offer from before the calendar shows the words the resident wrote.
    private static IReadOnlyList<string> OfferTimes(VolunteerOffer o, ILookup<int, FreeTime> times, DateTime now) =>
        times.Contains(o.Id) ? times[o.Id].OrderBy(t => t.Id).Select(t => FreeTimes.Words(t, AmmanTime.Today(now))).ToList() : o.Availability.Length > 0 ? [o.Availability] : [];

    private static AdCard Card(VolunteerAd a, List<Municipality> cityList, Dictionary<int, int> filled, DateTime now)
    {
        var city = cityList.FirstOrDefault(c => c.Id == a.MunicipalityId);
        return new AdCard(a.Id, a.Code, city?.Name ?? "", city?.Code ?? "", a.MunicipalityId, a.Kind, a.Title, a.Details, a.Place, a.StartsAt, a.EndsAt,
            a.Spots, filled.GetValueOrDefault(a.Id), a.ClosedAt is not null, now, a.PhotoUrl);
    }

    private static string ThingName(VolunteerOffer o) => o.Thing!.Type == Statuses.ThingType.Space ? o.What : $"{o.What}, {ThingUnits.Words(o.Thing.Quantity, o.Thing.Unit)}";

    private static string? LinkText(VolunteerOffer o, List<VolunteerAd> cityAds, Dictionary<int, string> reportLabels) =>
        o.AdId is int adId ? cityAds.FirstOrDefault(a => a.Id == adId)?.Title : o.ReportId is int reportId ? reportLabels.GetValueOrDefault(reportId, "a report") : null;

    private async Task<PolicyCard?> CurrentPolicyAsync(int municipalityId)
    {
        var p = (await policies.ListAsync(x => x.MunicipalityId == municipalityId)).MaxBy(x => x.Version);
        return p is null ? null : new PolicyCard(p.Version, p.Body, p.Changes, p.PublishedAt);
    }

    private async Task<(int? Version, DateTime? SignedOn)> LastSignatureAsync(int userId)
    {
        var mine = await signatures.ListAsync(s => s.UserId == userId);
        if (mine.Count == 0) return (null, null);
        var versions = (await policies.ListAsync()).ToDictionary(p => p.Id, p => p.Version);
        var last = mine.Where(s => versions.ContainsKey(s.PolicyId)).MaxBy(s => versions[s.PolicyId]);
        return last is null ? (null, null) : (versions[last.PolicyId], last.SignedAt);
    }

    private async Task<Dictionary<int, AppUser>> UsersByIdAsync(IEnumerable<int> ids)
    {
        var wanted = ids.Distinct().ToList();
        return (await users.ListAsync(u => wanted.Contains(u.Id))).ToDictionary(u => u.Id);
    }

    private static string AreaOf(AppUser? user, Dictionary<int, string> areaNames) =>
        user?.HomeAreaId is int id && areaNames.TryGetValue(id, out var name) ? name : "";
}
