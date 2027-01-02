using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Repositories;

/// <summary>What the suggestions for an ad need, and what the AI said about its skills and things.</summary>
public interface IVolunteerFitRepository : IRepository<VolunteerFit>
{
    /// <summary>Only answers of the rules of today.</summary>
    Task<List<VolunteerFit>> ListForAdsAsync(IReadOnlyCollection<int> adIds);
    /// <summary>Deletes the answers of ads that are closed or over, and those of older rules, so they are asked again.</summary>
    Task ForgetOldAsync(DateTime now);
    /// <summary>
    /// The offers of this city that wait for its answer, with their times, their thing and who offers; of one person with <paramref name="userId"/>. Only to read.
    /// A thing that was offered for one ad already is not among them: it stands on that ad.
    /// </summary>
    Task<List<VolunteerOffer>> ListNewOffersAsync(int municipalityId, int? userId = null);
    /// <summary>Who applied to these ads and did not take it back, and who was ever invited, also residents of other cities: they are not suggested again.</summary>
    Task<ILookup<int, int>> ListAppliedAsync(IReadOnlyCollection<int> adIds);
    /// <summary>How often each of these people helped this city in a year: work or things that really arrived.</summary>
    Task<Dictionary<int, int>> CountHelpedAsync(int municipalityId, int year, IReadOnlyCollection<int> userIds);
}

public sealed class VolunteerFitRepository(ApplicationDbContext db) : Repository<VolunteerFit>(db), IVolunteerFitRepository
{
    public Task<List<VolunteerFit>> ListForAdsAsync(IReadOnlyCollection<int> adIds) => Set.AsNoTracking().Where(f => adIds.Contains(f.AdId) && f.Model.EndsWith(FitWords.Rules)).ToListAsync();

    public Task ForgetOldAsync(DateTime now) => Set.Where(f => f.Ad.ClosedAt != null || (f.Ad.EndsAt ?? f.Ad.StartsAt) < now || !f.Model.EndsWith(FitWords.Rules)).ExecuteDeleteAsync();

    public Task<List<VolunteerOffer>> ListNewOffersAsync(int municipalityId, int? userId) =>
        Db.VolunteerOffers.AsNoTracking().Include(o => o.User).Include(o => o.FreeTimes).ThenInclude(t => t.Dates).Include(o => o.Thing!.Photos.OrderBy(p => p.SortOrder)).AsSplitQuery()
            .Where(o => o.MunicipalityId == municipalityId && o.Status == Statuses.VolunteerOfferStatus.New && o.AdId == null && (userId == null || o.UserId == userId)).OrderBy(o => o.Id).ToListAsync();

    public async Task<ILookup<int, int>> ListAppliedAsync(IReadOnlyCollection<int> adIds) =>
        (await Db.VolunteerApplications.IgnoreQueryFilters().Where(a => adIds.Contains(a.AdId) && (a.Status != Statuses.VolunteerApplicationStatus.Withdrawn || a.InvitedTimes > 0))
            .Select(a => new { a.AdId, a.UserId }).ToListAsync()).ToLookup(a => a.AdId, a => a.UserId);

    public async Task<Dictionary<int, int>> CountHelpedAsync(int municipalityId, int year, IReadOnlyCollection<int> userIds)
    {
        // The filters are off because people of other cities help too; the city that got the help is named in both questions.
        var joined = await Db.VolunteerApplications.IgnoreQueryFilters()
            .Where(a => userIds.Contains(a.UserId) && a.Ad.MunicipalityId == municipalityId && a.Ad.StartsAt >= AmmanTime.YearStart(year) && a.Ad.StartsAt < AmmanTime.YearStart(year + 1) && (a.HoursGiven != null || a.ItemsGiven != null))
            .Select(a => a.UserId).ToListAsync();
        var offered = await Db.VolunteerOffers.IgnoreQueryFilters()
            .Where(o => userIds.Contains(o.UserId) && o.MunicipalityId == municipalityId && o.ReceivedAt >= AmmanTime.YearStart(year) && o.ReceivedAt < AmmanTime.YearStart(year + 1))
            .Select(o => o.UserId).ToListAsync();
        return joined.Concat(offered).CountBy(id => id).ToDictionary();
    }
}
