using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Data.Views;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>Help a city got in a year from one ad: how many people were accepted and how many hours they gave.</summary>
public sealed record AdHelp(string Title, string Kind, int People, decimal Hours, int Month = 0);

/// <summary>One person who applied to an ad, with the city they live in (people of any city can apply).</summary>
public sealed record ApplicantRow(int Id, int AdId, string Name, int? MunicipalityId, string? Note, string Status, decimal? HoursGiven, string? ItemsGiven);

/// <summary>A person accepted to help with a report: through an ad for it, or with an offer used on it.</summary>
public sealed record ReportHelperRow(int UserId, string Name, int? HomeCityId, string? HomeCity, string Kind, string What, decimal? Hours, string? Items);

/// <summary>A report an ad or an offer can be linked to. <see cref="Open"/> is false once it is finished.</summary>
public sealed record ReportChoice(int Id, string Reference, string Title, bool Open)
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
    /// <summary>The newest reports that still need work, plus the ones named in <paramref name="alsoIds"/> whatever their stage.</summary>
    Task<List<ReportChoice>> ListReportChoicesAsync(int? municipalityId, IReadOnlyCollection<int> alsoIds);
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
            .Select(a => new ApplicantRow(a.Id, a.AdId, a.User.FullName, a.User.MunicipalityId, a.Note, a.Status, a.HoursGiven, a.ItemsGiven))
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
            .Where(a => a.HoursGiven != null && a.Ad.MunicipalityId == municipalityId && a.Ad.StartsAt.Year == year)
            .SumAsync(a => a.HoursGiven ?? 0m)
        + await Db.VolunteerOffers
            .Where(o => o.HoursGiven != null && o.MunicipalityId == municipalityId && o.ReceivedAt!.Value.Year == year)
            .SumAsync(o => o.HoursGiven ?? 0m);

    public async Task<List<AdHelp>> ListHelpAsync(int municipalityId, int year)
    {
        var rows = await Db.VolunteerApplications
            .Where(a => a.Status == Statuses.VolunteerApplicationStatus.Accepted && a.Ad.MunicipalityId == municipalityId && a.Ad.StartsAt.Year == year)
            .Select(a => new { a.AdId, a.Ad.Title, a.Ad.Kind, a.Ad.StartsAt.Month, Hours = a.HoursGiven ?? 0m }).ToListAsync();
        var received = await Db.VolunteerOffers
            .Where(o => o.ReceivedAt != null && o.MunicipalityId == municipalityId && o.ReceivedAt.Value.Year == year)
            .Select(o => new AdHelp(o.What, o.Kind, 1, o.HoursGiven ?? 0m, o.ReceivedAt!.Value.Month)).ToListAsync();
        return rows.GroupBy(r => r.AdId).Select(g => new AdHelp(g.First().Title, g.First().Kind, g.Count(), g.Sum(x => x.Hours), g.First().Month)).Concat(received).OrderByDescending(h => h.Hours).ToList();
    }

    public async Task<List<ReportHelperRow>> ListReportHelpersAsync(int reportId)
    {
        var applied = await Db.VolunteerApplications.IgnoreQueryFilters()
            .Where(a => a.Ad.ReportId == reportId && a.Status == Statuses.VolunteerApplicationStatus.Accepted)
            .OrderBy(a => a.DecidedAt)
            .Select(a => new ReportHelperRow(a.UserId, a.User.FullName, a.User.MunicipalityId, a.User.Municipality!.Name, a.Ad.Kind, a.Ad.Title, a.HoursGiven, a.ItemsGiven))
            .ToListAsync();
        // An offer reaches a report directly, or through the ad it was used for.
        var offered = await Db.VolunteerOffers.IgnoreQueryFilters()
            .Where(o => (o.ReportId == reportId || o.Ad!.ReportId == reportId) && o.Status == Statuses.VolunteerOfferStatus.Accepted)
            .OrderBy(o => o.DecidedAt)
            .Select(o => new ReportHelperRow(o.UserId, o.User.FullName, o.User.MunicipalityId, o.User.Municipality!.Name, o.Kind, o.What, o.HoursGiven, o.ItemsGiven))
            .ToListAsync();
        return [.. applied, .. offered];
    }

    private static readonly string[] FinishedStages =
        [Statuses.ReportStage.Closed, Statuses.ReportStage.Rejected, Statuses.ReportStage.Merged, Statuses.ReportStage.Withdrawn];

    public async Task<List<ReportChoice>> ListReportChoicesAsync(int? municipalityId, IReadOnlyCollection<int> alsoIds)
    {
        var mine = Db.Reports.Where(r => municipalityId == null || r.MunicipalityId == municipalityId);
        var open = await mine.Where(r => !FinishedStages.Contains(r.Stage)).OrderByDescending(r => r.CreatedAt).Take(200)
            .Select(r => new ReportChoice(r.Id, r.Reference, r.Title, true)).ToListAsync();
        var missing = alsoIds.Except(open.Select(r => r.Id)).ToList();
        if (missing.Count == 0) return open;
        return [.. open, .. await mine.Where(r => missing.Contains(r.Id)).Select(r => new ReportChoice(r.Id, r.Reference, r.Title, false)).ToListAsync()];
    }
}
