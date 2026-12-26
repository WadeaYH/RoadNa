using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

public interface IThingCheckRepository : IRepository<VolunteerThingCheck>
{
    /// <summary>A check that still waits for its answer, with everything the AI needs, only to read. Null when it is finished or the offer moved on.</summary>
    Task<VolunteerThingCheck?> ReadOpenAsync(int checkId);
    /// <summary>The same check to change, with its thing and offer.</summary>
    Task<VolunteerThingCheck?> GetOpenAsync(int checkId);
    /// <summary>The next check for the AI in all cities, new ones first, then the ones it could not answer before. Null when nothing is due.</summary>
    Task<int?> NextDueAsync(DateTime now, IReadOnlyCollection<int> except);
    /// <summary>The checks of an offer that are not finished.</summary>
    Task<List<VolunteerThingCheck>> ListOpenAsync(int offerId);
    /// <summary>The newest check of an offer of this person, with its problems and its thing. Only to read.</summary>
    Task<VolunteerThingCheck?> ReadLatestAsync(int offerId, int userId);
    /// <summary>The newest check of each of these offers, with its problems.</summary>
    Task<Dictionary<int, VolunteerThingCheck>> ListLatestAsync(IReadOnlyCollection<int> offerIds);
    Task<int> CountSinceAsync(int userId, DateTime since);
}

public sealed class ThingCheckRepository(ApplicationDbContext db) : Repository<VolunteerThingCheck>(db), IThingCheckRepository
{
    private IQueryable<VolunteerThingCheck> Open => Set.Where(c => c.FinishedAt == null && c.Thing.Offer.Status == Statuses.VolunteerOfferStatus.Checking);

    public Task<VolunteerThingCheck?> ReadOpenAsync(int checkId) =>
        Open.AsNoTracking().Include(c => c.Thing.Offer).Include(c => c.Thing.Photos.OrderBy(p => p.SortOrder)).FirstOrDefaultAsync(c => c.Id == checkId);

    public Task<VolunteerThingCheck?> GetOpenAsync(int checkId) => Open.Include(c => c.Thing.Offer).FirstOrDefaultAsync(c => c.Id == checkId);

    public Task<int?> NextDueAsync(DateTime now, IReadOnlyCollection<int> except) =>
        Open.Where(c => (c.NextTryAt == null || c.NextTryAt <= now) && !except.Contains(c.Id)).OrderBy(c => c.Tries).ThenBy(c => c.AskedAt).Select(c => (int?)c.Id).FirstOrDefaultAsync();

    public Task<List<VolunteerThingCheck>> ListOpenAsync(int offerId) => Set.Where(c => c.OfferId == offerId && c.FinishedAt == null).ToListAsync();

    public Task<VolunteerThingCheck?> ReadLatestAsync(int offerId, int userId) =>
        Set.AsNoTracking().Include(c => c.Problems).Include(c => c.Thing.Offer).Where(c => c.OfferId == offerId && c.Thing.Offer.UserId == userId).OrderByDescending(c => c.Id).FirstOrDefaultAsync();

    public async Task<Dictionary<int, VolunteerThingCheck>> ListLatestAsync(IReadOnlyCollection<int> offerIds)
    {
        var newest = Set.Where(c => offerIds.Contains(c.OfferId)).GroupBy(c => c.OfferId).Select(g => g.Max(c => c.Id));
        return await Set.AsNoTracking().Include(c => c.Problems).Where(c => newest.Contains(c.Id)).ToDictionaryAsync(c => c.OfferId);
    }

    public Task<int> CountSinceAsync(int userId, DateTime since) => Set.CountAsync(c => c.Thing.Offer.UserId == userId && c.AskedAt > since);
}
