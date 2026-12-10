using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface IMunicipalityRepository : IRepository<Municipality>
{
    Task<Municipality?> FindByCodeAsync(string code);
}

public sealed class MunicipalityRepository(ApplicationDbContext db) : Repository<Municipality>(db), IMunicipalityRepository
{
    public Task<Municipality?> FindByCodeAsync(string code) => Set.FirstOrDefaultAsync(m => m.Code == code);
}
