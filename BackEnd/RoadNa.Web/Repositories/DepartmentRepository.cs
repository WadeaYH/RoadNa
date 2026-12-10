using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface IDepartmentRepository : IRepository<Department>
{
    /// <summary>The department of a city that fixes a category (each city decides), or null if none is set.</summary>
    Task<Department?> FindForCategoryAsync(int municipalityId, int categoryId);
}

public sealed class DepartmentRepository(ApplicationDbContext db) : Repository<Department>(db), IDepartmentRepository
{
    public Task<Department?> FindForCategoryAsync(int municipalityId, int categoryId) =>
        Db.DepartmentCategories.Where(x => x.MunicipalityId == municipalityId && x.CategoryId == categoryId)
            .Select(x => x.Department).FirstOrDefaultAsync();
}
