using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface IAiBriefingRepository : IRepository<AiBriefing>
{
    /// <summary>The newest analysis of a city, or null.</summary>
    Task<AiBriefing?> LatestAsync(int municipalityId);
}

public sealed class AiBriefingRepository(ApplicationDbContext db) : Repository<AiBriefing>(db), IAiBriefingRepository
{
    public Task<AiBriefing?> LatestAsync(int municipalityId) =>
        Set.Where(b => b.MunicipalityId == municipalityId).OrderByDescending(b => b.GeneratedAt).FirstOrDefaultAsync();
}
