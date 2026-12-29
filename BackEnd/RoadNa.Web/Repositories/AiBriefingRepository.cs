using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface IAiBriefingRepository : IRepository<AiBriefing>
{
    /// <summary>The newest analysis of a city, or null.</summary>
    Task<AiBriefing?> LatestAsync(int municipalityId);
    /// <summary>The newest analysis the model wrote before a moment, or null.</summary>
    Task<AiBriefing?> LatestByModelBeforeAsync(int municipalityId, DateTime before);
    /// <summary>How many analyses of a city the model wrote since a moment.</summary>
    Task<int> CountByModelSinceAsync(int municipalityId, DateTime since);
}

public sealed class AiBriefingRepository(ApplicationDbContext db) : Repository<AiBriefing>(db), IAiBriefingRepository
{
    public Task<AiBriefing?> LatestAsync(int municipalityId) =>
        Set.Where(b => b.MunicipalityId == municipalityId).OrderByDescending(b => b.GeneratedAt).FirstOrDefaultAsync();

    public Task<AiBriefing?> LatestByModelBeforeAsync(int municipalityId, DateTime before) =>
        Set.Where(b => b.MunicipalityId == municipalityId && b.ByModel && b.GeneratedAt < before).OrderByDescending(b => b.GeneratedAt).FirstOrDefaultAsync();

    public Task<int> CountByModelSinceAsync(int municipalityId, DateTime since) =>
        Set.CountAsync(b => b.MunicipalityId == municipalityId && b.ByModel && b.GeneratedAt >= since);
}
