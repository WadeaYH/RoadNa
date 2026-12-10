using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Data.Views;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>Help a city got in a year from one ad: how many people were accepted and how many hours they gave.</summary>
public sealed record AdHelp(string Title, string Kind, int People, decimal Hours);

/// <summary>One person who applied to an ad, with the city they live in (people of any city can apply).</summary>
public sealed record ApplicantRow(int Id, int AdId, string Name, int? MunicipalityId, string? Note, string Status, decimal? HoursGiven);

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
    /// <summary>Hours given in a year to the ads of one city (hours are recorded after the job).</summary>
    Task<decimal> SumHoursAsync(int municipalityId, int year);
    /// <summary>The city's ads of a year that have accepted people, with the hours recorded for them.</summary>
    Task<List<AdHelp>> ListHelpAsync(int municipalityId, int year);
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
            .Select(a => new ApplicantRow(a.Id, a.AdId, a.User.FullName, a.User.MunicipalityId, a.Note, a.Status, a.HoursGiven))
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
            .SumAsync(a => a.HoursGiven ?? 0m);

    public async Task<List<AdHelp>> ListHelpAsync(int municipalityId, int year)
    {
        var rows = await Db.VolunteerApplications
            .Where(a => a.Status == Statuses.VolunteerApplicationStatus.Accepted && a.Ad.MunicipalityId == municipalityId && a.Ad.StartsAt.Year == year)
            .Select(a => new { a.AdId, a.Ad.Title, a.Ad.Kind, Hours = a.HoursGiven ?? 0m }).ToListAsync();
        return rows.GroupBy(r => r.AdId).Select(g => new AdHelp(g.First().Title, g.First().Kind, g.Count(), g.Sum(x => x.Hours))).OrderByDescending(h => h.Hours).ToList();
    }
}
