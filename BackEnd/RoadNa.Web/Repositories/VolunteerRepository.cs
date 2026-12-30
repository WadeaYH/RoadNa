using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Data.Views;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>Help a city got in a year from one ad: how many people were accepted and how many hours they gave.</summary>
public sealed record AdHelp(string Title, string Kind, int People, decimal Hours, int Month = 0);

/// <summary>One person who applied to an ad, with the city they live in (people of any city can apply).</summary>
public sealed record ApplicantRow(int Id, int AdId, string Name, int? MunicipalityId, string? Note, string Status, decimal? HoursGiven, string? ItemsGiven,
    int UserId, int? DecidedById, DateTime? DecidedAt, int InvitedTimes, DateTime AppliedAt);

/// <summary>A person accepted to help with a report: through an ad for it, or with an offer used on it. <see cref="AskId"/>: the city asked them for it, with a day and hours.</summary>
public sealed record ReportHelperRow(int UserId, string Name, int? HomeCityId, string? HomeCity, string Kind, string What, decimal? Hours, string? Items, int? AskId = null);

/// <summary>A report an ad or an offer can be linked to. <see cref="Open"/> is false once it is finished.</summary>
public sealed record ReportChoice(int Id, string Reference, string Title, bool Open, string? Area = null)
{
    public string Label => $"{Reference}: {Title}";
}

public interface IVolunteerRepository : IRepository<VolunteerAd>
{
    /// <summary>Ads that are not closed and not over, soonest first. Every city's ads: residents of any city can see them.</summary>
    Task<List<VolunteerAd>> ListOpenAsync(DateTime now);
    /// <summary>How many places an ad has and how many accepted people fill them, or null if there is no such ad.</summary>
    Task<VolunteerAdPlacesRow?> GetPlacesAsync(int adId);
    /// <summary>Accepted people per ad, for the given ads.</summary>
    Task<Dictionary<int, int>> ListFilledAsync(IReadOnlyCollection<int> adIds);
    /// <summary>Everyone who applied to the given ads, even residents of other cities (their rows are normally hidden).</summary>
    Task<List<ApplicantRow>> ListApplicantsAsync(IReadOnlyCollection<int> adIds);
    Task<string> NextCodeAsync(int year);
    /// <summary>Hours given to one city in a year, through its ads and through offers it received.</summary>
    Task<decimal> SumHoursAsync(int municipalityId, int year);
    /// <summary>The city's ads of a year that have accepted people, and the offers it received, with the hours recorded for them.</summary>
    Task<List<AdHelp>> ListHelpAsync(int municipalityId, int year);
    /// <summary>Everyone accepted to help with a report, also residents of other cities. Check first that the reader may see the report.</summary>
    Task<List<ReportHelperRow>> ListReportHelpersAsync(int reportId);
    /// <summary>The city's ads that are still open, and finished ones where someone still waits for an answer; newest start first.</summary>
    Task<List<VolunteerAd>> ListCurrentAsync(int? municipalityId, DateTime now);
    /// <summary>One page of the city's closed and past ads, newest start first.</summary>
    Task<Paged<VolunteerAd>> PagePastAsync(int? municipalityId, DateTime now, int page, int size);
    /// <summary>One offer with its times, and the thing with its pictures, to change it.</summary>
    Task<VolunteerOffer?> GetOfferAsync(int offerId);
    /// <summary>The offers of the manager's city that still need something, newest first: new ones, questions that wait for the person, accepted ones that did not arrive, and lent things to give back.</summary>
    Task<List<VolunteerOffer>> ListOpenOffersAsync(DateTime now);
    /// <summary>These pictures, only when they belong to offers of this person.</summary>
    Task<List<VolunteerThingPhoto>> ListPhotosAsync(int userId, IReadOnlyCollection<int> photoIds);
    /// <summary>The facts and pictures of the things in these offers, by offer.</summary>
    Task<Dictionary<int, VolunteerThing>> ListThingsAsync(IReadOnlyCollection<int> offerIds);
    /// <summary>One page of the offers that need nothing more: refused, asked but never answered, or received (and given back, when it was lent).</summary>
    Task<Paged<VolunteerOffer>> PageAnsweredOffersAsync(DateTime now, int page, int size);
    /// <summary>Is this question of the city still waiting for an answer?</summary>
    Task<bool> IsAskOpenAsync(int offerId, DateTime now);
    /// <summary>Did the city ask this person for this report before? Questions that ended without an answer do not count.</summary>
    Task<string?> AskBeforeAsync(int userId, int reportId, DateTime now);
    /// <summary>
    /// How many questions wait for each of these people now: invitations to ads and questions for reports, of every city. Only the number:
    /// which city asked, or for what, never leaves this method.
    /// </summary>
    Task<Dictionary<int, int>> CountOpenQuestionsAsync(IReadOnlyCollection<int> userIds, DateTime now);
    /// <summary>The ad of one application, read before the lock is taken.</summary>
    Task<int?> AdOfApplicationAsync(int applicationId);
    /// <summary>The ad this offer was made for, while it has no answer. Read before the lock is taken.</summary>
    Task<int?> AdOfOpenOfferAsync(int offerId);
    /// <summary>Ads of the city that are closed or over, and still have a thing that was offered for them.</summary>
    Task<List<int>> ListOldAdsWithThingsAsync(int municipalityId, DateTime now);
    /// <summary>Who hears an answer: the manager who asked, or the managers the city has now when that account is off.</summary>
    Task<List<int>> ListHearersAsync(int municipalityId, int? askedById);
    /// <summary>Who offered a thing for these ads that waits for its check. The city does not see the thing yet.</summary>
    Task<ILookup<int, int>> ListCheckingForAdsAsync(IReadOnlyCollection<int> adIds);
    /// <summary>When the people behind these offers are free, by offer. Offers from before the calendar have none.</summary>
    Task<ILookup<int, FreeTime>> ListOfferTimesAsync(IReadOnlyCollection<int> offerIds);
    /// <summary>These reports of the city, whatever their stage, to name what an ad or offer is linked to.</summary>
    Task<List<ReportChoice>> ListReportLabelsAsync(int? municipalityId, IReadOnlyCollection<int> ids);
    /// <summary>The city's newest reports that can still get volunteers; the words look in the number, title and area.</summary>
    Task<List<ReportChoice>> SearchOpenReportsAsync(int? municipalityId, string? words, int take);
}

public sealed class VolunteerRepository(ApplicationDbContext db) : Repository<VolunteerAd>(db), IVolunteerRepository
{
    public Task<List<VolunteerAd>> ListOpenAsync(DateTime now) =>
        Set.Where(a => a.ClosedAt == null && (a.EndsAt ?? a.StartsAt) >= now).OrderBy(a => a.StartsAt).ToListAsync();

    public Task<VolunteerAdPlacesRow?> GetPlacesAsync(int adId) =>
        Db.VolunteerAdPlaces.Where(p => p.AdId == adId).FirstOrDefaultAsync();

    public async Task<Dictionary<int, int>> ListFilledAsync(IReadOnlyCollection<int> adIds) =>
        await Db.VolunteerAdPlaces.Where(p => adIds.Contains(p.AdId)).ToDictionaryAsync(p => p.AdId, p => p.Filled);

    public Task<List<ApplicantRow>> ListApplicantsAsync(IReadOnlyCollection<int> adIds) =>
        Db.VolunteerApplications.IgnoreQueryFilters().Where(a => adIds.Contains(a.AdId))
            .OrderBy(a => a.AppliedAt)
            .Select(a => new ApplicantRow(a.Id, a.AdId, a.User.FullName, a.User.MunicipalityId, a.Note, a.Status, a.HoursGiven, a.ItemsGiven,
                a.UserId, a.DecidedById, a.DecidedAt, a.InvitedTimes, a.AppliedAt))
            .ToListAsync();

    public async Task<string> NextCodeAsync(int year)
    {
        var prefix = $"VA-{year}-";
        var last = await Set.Where(a => a.Code.StartsWith(prefix)).OrderByDescending(a => a.Code).Select(a => a.Code).FirstOrDefaultAsync();
        var next = last is not null && int.TryParse(last[prefix.Length..], out var n) ? n + 1 : 1;
        return $"{prefix}{next:0000}";
    }

    public async Task<decimal> SumHoursAsync(int municipalityId, int year) =>
        await Db.VolunteerApplications
            .Where(a => a.HoursGiven != null && a.Ad.MunicipalityId == municipalityId && a.Ad.StartsAt >= AmmanTime.YearStart(year) && a.Ad.StartsAt < AmmanTime.YearStart(year + 1))
            .SumAsync(a => a.HoursGiven ?? 0m)
        + await Db.VolunteerOffers
            .Where(o => o.HoursGiven != null && o.MunicipalityId == municipalityId && o.ReceivedAt >= AmmanTime.YearStart(year) && o.ReceivedAt < AmmanTime.YearStart(year + 1))
            .SumAsync(o => o.HoursGiven ?? 0m);

    public async Task<List<AdHelp>> ListHelpAsync(int municipalityId, int year)
    {
        var rows = await Db.VolunteerApplications
            .Where(a => a.Status == Statuses.VolunteerApplicationStatus.Accepted && !CountsAsThing.Any(id => id == a.Id) && a.Ad.MunicipalityId == municipalityId && a.Ad.StartsAt >= AmmanTime.YearStart(year) && a.Ad.StartsAt < AmmanTime.YearStart(year + 1))
            .Select(a => new { a.AdId, a.Ad.Title, a.Ad.Kind, a.Ad.StartsAt.AddHours(3).Month, Hours = a.HoursGiven ?? 0m }).ToListAsync();
        var received = await Db.VolunteerOffers
            .Where(o => o.ReceivedAt != null && o.MunicipalityId == municipalityId && o.ReceivedAt >= AmmanTime.YearStart(year) && o.ReceivedAt < AmmanTime.YearStart(year + 1))
            .Select(o => new AdHelp(o.What, o.Kind, 1, o.HoursGiven ?? 0m, o.ReceivedAt!.Value.AddHours(3).Month)).ToListAsync();
        return rows.GroupBy(r => r.AdId).Select(g => new AdHelp(g.First().Title, g.First().Kind, g.Count(), g.Sum(x => x.Hours), g.First().Month)).Concat(received).OrderByDescending(h => h.Hours).ToList();
    }

    // Somebody who came with a thing for the ad is saved twice: their place on the ad, and the thing itself. The thing counts, so nobody is counted two times.
    private IQueryable<int> CountsAsThing => Db.VolunteerApplications.IgnoreQueryFilters()
        .Where(a => a.InvitedTimes > 0 && a.Ad.Kind == Statuses.VolunteerAdKind.Resources && a.HoursGiven == null && a.ItemsGiven == null
            && Db.VolunteerOffers.IgnoreQueryFilters().Any(o => o.AdId == a.AdId && o.UserId == a.UserId && o.Status == Statuses.VolunteerOfferStatus.Accepted))
        .Select(a => a.Id);

    public async Task<List<ReportHelperRow>> ListReportHelpersAsync(int reportId)
    {
        var applied = await Db.VolunteerApplications.IgnoreQueryFilters()
            .Where(a => a.Ad.ReportId == reportId && a.Status == Statuses.VolunteerApplicationStatus.Accepted && !CountsAsThing.Any(id => id == a.Id))
            .OrderBy(a => a.DecidedAt)
            .Select(a => new ReportHelperRow(a.UserId, a.User.FullName, a.User.MunicipalityId, a.User.Municipality!.Name, a.Ad.Kind, a.Ad.Title, a.HoursGiven, a.ItemsGiven))
            .ToListAsync();
        // An offer reaches a report directly, or through the ad it was used for.
        var offered = await Db.VolunteerOffers.IgnoreQueryFilters()
            .Where(o => (o.ReportId == reportId || o.Ad!.ReportId == reportId) && o.Status == Statuses.VolunteerOfferStatus.Accepted)
            .OrderBy(o => o.DecidedAt)
            .Select(o => new ReportHelperRow(o.UserId, o.User.FullName, o.User.MunicipalityId, o.User.Municipality!.Name, o.Kind, o.What, o.HoursGiven, o.ItemsGiven, o.DecidedById == o.UserId ? o.Id : null))
            .ToListAsync();
        return [.. applied, .. offered];
    }

    public async Task<List<VolunteerAd>> ListCurrentAsync(int? municipalityId, DateTime now)
    {
        // Applications of other cities' residents are normally hidden; only the ids of the city's own ads are read from them.
        var waiting = await Db.VolunteerApplications.IgnoreQueryFilters()
            .Where(a => a.Status == Statuses.VolunteerApplicationStatus.Pending && (municipalityId == null || a.Ad.MunicipalityId == municipalityId))
            .Select(a => a.AdId).Distinct().ToListAsync();
        return await Set.Where(a => (municipalityId == null || a.MunicipalityId == municipalityId)
                && ((a.ClosedAt == null && (a.EndsAt ?? a.StartsAt) >= now) || waiting.Contains(a.Id)))
            .OrderByDescending(a => a.StartsAt).ThenByDescending(a => a.Id).ToListAsync();
    }

    public Task<Paged<VolunteerAd>> PagePastAsync(int? municipalityId, DateTime now, int page, int size) =>
        Set.Where(a => (municipalityId == null || a.MunicipalityId == municipalityId) && (a.ClosedAt != null || (a.EndsAt ?? a.StartsAt) < now))
            .OrderByDescending(a => a.StartsAt).ThenByDescending(a => a.Id).ToPagedAsync(page, size);

    public Task<VolunteerOffer?> GetOfferAsync(int offerId) =>
        Db.VolunteerOffers.Include(o => o.FreeTimes).ThenInclude(t => t.Dates).Include(o => o.Thing!.Photos).AsSplitQuery().FirstOrDefaultAsync(o => o.Id == offerId);

    // A question of the city waits while the report is open and the time is not over. Nothing closes it: after that it only counts as not answered.
    private IQueryable<VolunteerOffer> OpenAsks(DateTime now)
    {
        var (today, minute) = (AmmanTime.Today(now), (int)AmmanTime.ToLocal(now).TimeOfDay.TotalMinutes);
        return Db.VolunteerOffers.Where(o => o.Status == Statuses.VolunteerOfferStatus.Asked && Statuses.OpenReportStages.Contains(o.Report!.Stage)
            && o.FreeTimes.Any(t => t.EndsOn > today || (t.EndsOn == today && t.ToMinute > minute)));
    }

    // The same rule as InviteRules.State: it waits for seven days, until the ad starts or is closed. A full ad has saved its open ones as "ended".
    private IQueryable<VolunteerApplication> OpenInvitations(DateTime now)
    {
        var oldest = now.AddDays(-Services.Volunteers.InviteRules.DaysToAnswer);
        return Db.VolunteerApplications.Where(a => a.Status == Statuses.VolunteerApplicationStatus.Invited && a.AppliedAt > oldest && a.Ad.ClosedAt == null && a.Ad.StartsAt > now);
    }

    public async Task<Dictionary<int, int>> CountOpenQuestionsAsync(IReadOnlyCollection<int> userIds, DateTime now)
    {
        // The city filter is off on purpose: the limit counts the questions of all cities together. Only the number leaves this method.
        var invited = await OpenInvitations(now).IgnoreQueryFilters().Where(a => userIds.Contains(a.UserId)).Select(a => a.UserId).ToListAsync();
        var asked = await OpenAsks(now).IgnoreQueryFilters().Where(o => userIds.Contains(o.UserId)).Select(o => o.UserId).ToListAsync();
        return invited.Concat(asked).CountBy(id => id).ToDictionary();
    }

    public Task<int?> AdOfApplicationAsync(int applicationId) => Db.VolunteerApplications.Where(a => a.Id == applicationId).Select(a => (int?)a.AdId).FirstOrDefaultAsync();

    public Task<int?> AdOfOpenOfferAsync(int offerId) =>
        Db.VolunteerOffers.Where(o => o.Id == offerId && (o.Status == Statuses.VolunteerOfferStatus.New || o.Status == Statuses.VolunteerOfferStatus.Checking)).Select(o => o.AdId).FirstOrDefaultAsync();

    public Task<List<int>> ListOldAdsWithThingsAsync(int municipalityId, DateTime now) =>
        Set.Where(a => a.MunicipalityId == municipalityId && (a.ClosedAt != null || (a.EndsAt ?? a.StartsAt) < now)
                && Db.VolunteerOffers.Any(o => o.AdId == a.Id && (o.Status == Statuses.VolunteerOfferStatus.New || o.Status == Statuses.VolunteerOfferStatus.Checking)))
            .Select(a => a.Id).ToListAsync();

    public async Task<List<int>> ListHearersAsync(int municipalityId, int? askedById)
    {
        // A resident of another city can answer too, and the managers of this city are hidden from them. Only their numbers are read, to send the message.
        var people = Db.Users.IgnoreQueryFilters().Where(u => u.IsActive);
        var asker = await people.Where(u => u.Id == askedById && (u.Role == Statuses.AppUserRole.Manager || u.Role == Statuses.AppUserRole.Admin)).Select(u => u.Id).ToListAsync();
        return asker.Count > 0 ? asker : await people.Where(u => u.MunicipalityId == municipalityId && u.Role == Statuses.AppUserRole.Manager).Select(u => u.Id).ToListAsync();
    }

    public async Task<ILookup<int, int>> ListCheckingForAdsAsync(IReadOnlyCollection<int> adIds) =>
        (await Db.VolunteerOffers.Where(o => o.AdId != null && adIds.Contains(o.AdId.Value) && o.Status == Statuses.VolunteerOfferStatus.Checking).Select(o => new { AdId = o.AdId!.Value, o.UserId }).ToListAsync())
        .ToLookup(o => o.AdId, o => o.UserId);

    public Task<bool> IsAskOpenAsync(int offerId, DateTime now) => OpenAsks(now).AnyAsync(o => o.Id == offerId);

    public async Task<string?> AskBeforeAsync(int userId, int reportId, DateTime now) =>
        await OpenAsks(now).AnyAsync(o => o.UserId == userId && o.ReportId == reportId) ? Statuses.VolunteerOfferStatus.Asked
        : await Db.VolunteerOffers.AnyAsync(o => o.UserId == userId && o.ReportId == reportId && o.DecidedById == userId && o.Status == Statuses.VolunteerOfferStatus.Declined) ? Statuses.VolunteerOfferStatus.Declined : null;

    public Task<List<VolunteerOffer>> ListOpenOffersAsync(DateTime now) =>
        Db.VolunteerOffers.Where(o => o.Status == Statuses.VolunteerOfferStatus.New || OpenAsks(now).Any(a => a.Id == o.Id)
                || (o.Status == Statuses.VolunteerOfferStatus.Accepted && (o.ReceivedAt == null || (o.Thing != null && !o.Thing.Give && o.Thing.ReturnedAt == null))))
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).ToListAsync();

    public Task<List<VolunteerThingPhoto>> ListPhotosAsync(int userId, IReadOnlyCollection<int> photoIds) =>
        Db.VolunteerThingPhotos.Where(p => photoIds.Contains(p.Id) && p.Thing.Offer.UserId == userId).ToListAsync();

    public async Task<Dictionary<int, VolunteerThing>> ListThingsAsync(IReadOnlyCollection<int> offerIds) =>
        await Db.VolunteerThings.AsNoTracking().Include(t => t.Photos.OrderBy(p => p.SortOrder)).Where(t => offerIds.Contains(t.OfferId)).ToDictionaryAsync(t => t.OfferId);

    public Task<Paged<VolunteerOffer>> PageAnsweredOffersAsync(DateTime now, int page, int size) =>
        Db.VolunteerOffers.Where(o => o.Status == Statuses.VolunteerOfferStatus.Declined || (o.Status == Statuses.VolunteerOfferStatus.Asked && !OpenAsks(now).Any(a => a.Id == o.Id)) || (o.Status == Statuses.VolunteerOfferStatus.Accepted && o.ReceivedAt != null && (o.Thing == null || o.Thing.Give || o.Thing.ReturnedAt != null)))
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).ToPagedAsync(page, size);

    public async Task<ILookup<int, FreeTime>> ListOfferTimesAsync(IReadOnlyCollection<int> offerIds) =>
        (await Db.FreeTimes.AsNoTracking().Include(t => t.Dates).Where(t => t.OfferId != null && offerIds.Contains(t.OfferId.Value)).ToListAsync()).ToLookup(t => t.OfferId!.Value);

    public Task<List<ReportChoice>> ListReportLabelsAsync(int? municipalityId, IReadOnlyCollection<int> ids) =>
        Db.Reports.Where(r => (municipalityId == null || r.MunicipalityId == municipalityId) && ids.Contains(r.Id))
            .Select(r => new ReportChoice(r.Id, r.Reference, r.Title, Statuses.OpenReportStages.Contains(r.Stage), r.Area!.Name)).ToListAsync();

    public Task<List<ReportChoice>> SearchOpenReportsAsync(int? municipalityId, string? words, int take)
    {
        var open = Db.Reports.Where(r => (municipalityId == null || r.MunicipalityId == municipalityId) && Statuses.OpenReportStages.Contains(r.Stage));
        if (words is not null)
            open = open.WhereFound(words, r => r.Reference.Contains(words),
                part => r => NameSearch.Folded(r.Title).Contains(part) || NameSearch.Folded(r.Area!.Name).Contains(part));
        return open.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(take)
            .Select(r => new ReportChoice(r.Id, r.Reference, r.Title, true, r.Area!.Name)).ToListAsync();
    }
}
