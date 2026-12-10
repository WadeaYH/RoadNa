using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface IAreaRepository : IRepository<Area>
{
    Task<List<Area>> ListForMunicipalityAsync(int municipalityId);
}

public sealed class AreaRepository(ApplicationDbContext db) : Repository<Area>(db), IAreaRepository
{
    public Task<List<Area>> ListForMunicipalityAsync(int municipalityId) =>
        Set.Where(a => a.MunicipalityId == municipalityId).OrderBy(a => a.Name).ToListAsync();
}
