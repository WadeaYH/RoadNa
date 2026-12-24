using System.Globalization;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>A volunteer ad as a screen shows it: the city that posted it and how many places are taken.</summary>
public sealed record AdCard(int Id, string Code, string City, string CityCode, int CityId, string Kind, string Title, string? Details, string Place,
    DateTime StartsAt, DateTime? EndsAt, int Spots, int Filled, bool Closed, DateTime Now)
{
    public bool Full => Filled >= Spots;
    public bool Open => !Closed && (EndsAt ?? StartsAt) >= Now;
    /// <summary>"Sat 21 Nov, 8:00 am to 12:00 pm" in Jordan time.</summary>
    public string When => VolunteerText.When(StartsAt, EndsAt);
}

public sealed record ApplicantCard(int Id, string Name, bool FromOtherCity, string? Note, string Status, decimal? Hours, string? Items);
public sealed record ManagerAd(AdCard Ad, List<ApplicantCard> Applicants, string? Report);
public sealed record OfferCard(int Id, string From, string Area, string Kind, string What, string Availability, string Status, string? Reason, string? LinkedTo, DateTime SentAt,
    bool Received, decimal? Hours, string? Items);
public sealed record PolicyCard(int Version, string Body, string? Changes, DateTime PublishedAt)
{
    public string Published => AmmanTime.ToLocal(PublishedAt).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
}

/// <summary>The pages and filters of the manager's screen, as they are in its address.</summary>
public sealed record VolunteerPages(int Past = 1, int Answered = 1, int Volunteers = 1, string? Kind = null, string? Day = null);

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

public sealed record MyApplication(int Id, int AdId, string Title, string Kind, string City, string Place, DateTime StartsAt, string Status, string? Given)
{
    public string When => VolunteerText.When(StartsAt, null);
}
public sealed record MyOffer(int Id, string Kind, string What, string Availability, string Status, string? Reason, string? Given);
public sealed record CityChoice(int Id, string Name);

/// <summary>What a resident's volunteer screen shows.</summary>
public sealed record ResidentBoard(string Name, string CityName, int? CityId, PolicyCard? Policy, int? SignedVersion, DateTime? SignedOn, bool Available,
    List<AdCard> Ads, List<MyApplication> Applications, List<MyOffer> Offers,
    VolunteerProfile? Profile, List<CityChoice> Cities)
{
    public bool SignedCurrent => Policy is not null && SignedVersion == Policy.Version;

    /// <summary>The ad to show on other pages: one with free places, the resident's own city first.</summary>
    public AdCard? FirstOpenAd => Ads.Where(a => !a.Full).OrderByDescending(a => a.CityId == CityId).FirstOrDefault();
}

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

        var waiting = (await offers.ListAsync(o => o.Status == Statuses.VolunteerOfferStatus.New
                || (o.Status == Statuses.VolunteerOfferStatus.Accepted && o.ReceivedAt == null)))
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).ToList();
        var answered = await ads.PageAnsweredOffersAsync(pages.Answered, Paging.Rows);
        var offerRows = waiting.Concat(answered.Items).ToList();
        // An offer can be linked to an ad that is on another page.
        var otherAds = offerRows.Select(o => o.AdId).OfType<int>().Except(adIds).ToList();
        var linkAds = otherAds.Count == 0 ? shown : shown.Concat(await ads.ListAsync(a => otherAds.Contains(a.Id))).ToList();

        var reportIds = shown.Select(a => a.ReportId).Concat(offerRows.Select(o => o.ReportId)).OfType<int>().Distinct().ToList();
        var reportLabels = (await ads.ListReportLabelsAsync(municipalityId, reportIds)).ToDictionary(r => r.Id, r => r.Label);
        ManagerAd Managed(VolunteerAd a) => new(Card(a, cityList, filled, now),
            applicants[a.Id].Select(p => new ApplicantCard(p.Id, p.Name, p.MunicipalityId != a.MunicipalityId, p.Note, p.Status, p.HoursGiven, p.ItemsGiven)).ToList(),
            a.ReportId is int r ? reportLabels.GetValueOrDefault(r) : null);

        var offerUsers = await UsersByIdAsync(offerRows.Select(o => o.UserId));
        var areaNames = (await areas.ListAsync()).ToDictionary(a => a.Id, a => a.Name);
        OfferCard Offer(VolunteerOffer o) => new(o.Id, offerUsers.GetValueOrDefault(o.UserId)?.FullName ?? "Resident", AreaOf(offerUsers.GetValueOrDefault(o.UserId), areaNames),
            o.Kind, o.What, o.Availability, o.Status, o.DeclineReason, LinkText(o, linkAds, reportLabels), o.CreatedAt, o.ReceivedAt is not null, o.HoursGiven, o.ItemsGiven);

        var policy = municipalityId is int cityId ? await CurrentPolicyAsync(cityId) : null;
        var kind = pages.Kind is "work" or "lend" ? pages.Kind : null;
        var day = pages.Day is "sun" or "mon" or "tue" or "wed" or "thu" or "fri" or "sat" ? pages.Day : null;
        var volunteers = municipalityId is int c2 ? await profiles.PageForCityAsync(c2, kind, day, pages.Volunteers) : new Paged<VolunteerCard>([], 0, 1, Paging.Rows);
        var (all, ready) = municipalityId is int c4 ? await profiles.CountForCityAsync(c4) : (0, 0);

        var help = municipalityId is int c3 ? await ads.ListHelpAsync(c3, now.Year) : [];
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

        var applications2 = mine.OrderByDescending(a => a.AppliedAt).Where(a => cards.ContainsKey(a.AdId))
            .Select(a => new MyApplication(a.Id, a.AdId, cards[a.AdId].Title, cards[a.AdId].Kind, cards[a.AdId].City, cards[a.AdId].Place, cards[a.AdId].StartsAt, a.Status, HelpGiven.Text(a.HoursGiven, a.ItemsGiven))).ToList();
        var myOffers = (await offers.ListAsync(o => o.UserId == userId)).OrderByDescending(o => o.CreatedAt)
            .Where(o => o.Status != Statuses.VolunteerOfferStatus.Withdrawn)
            .Select(o => new MyOffer(o.Id, o.Kind, o.What, o.Availability, o.Status, o.DeclineReason, HelpGiven.Text(o.HoursGiven, o.ItemsGiven))).ToList();

        var policy = user.MunicipalityId is int cityId ? await CurrentPolicyAsync(cityId) : null;
        var (version, signedOn) = await LastSignatureAsync(userId);
        return new ResidentBoard(user.FullName, home?.Name ?? "your city", user.MunicipalityId, policy, version, signedOn, user.VolunteerAvailable,
            openAds.Select(a => cards[a.Id]).ToList(), applications2, myOffers,
            await profiles.GetAsync(userId),
            cityList.Where(c => c.Status == Statuses.MunicipalityStatus.Live || c.Id == user.MunicipalityId).OrderByDescending(c => c.Id == user.MunicipalityId).ThenBy(c => c.Name)
                .Select(c => new CityChoice(c.Id, c.Name)).ToList());
    }

    private static AdCard Card(VolunteerAd a, List<Municipality> cityList, Dictionary<int, int> filled, DateTime now)
    {
        var city = cityList.FirstOrDefault(c => c.Id == a.MunicipalityId);
        return new AdCard(a.Id, a.Code, city?.Name ?? "", city?.Code ?? "", a.MunicipalityId, a.Kind, a.Title, a.Details, a.Place, a.StartsAt, a.EndsAt,
            a.Spots, filled.GetValueOrDefault(a.Id), a.ClosedAt is not null, now);
    }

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
