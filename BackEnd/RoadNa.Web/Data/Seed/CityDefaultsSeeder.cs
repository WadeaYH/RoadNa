using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Cities;

namespace RoadNa.Web.Data.Seed;

/// <summary>
/// Gives a live city its first departments and deadlines (<see cref="CityDefaults"/>), so a new database works at once.
/// A city that has any of its own keeps exactly those: a department that was renamed or removed must not come back at the next start.
/// </summary>
public sealed class CityDefaultsSeeder : ISeeder
{
    public async Task SeedAsync(ApplicationDbContext db)
    {
        var liveCities = await db.Municipalities.Where(m => m.Status == Statuses.MunicipalityLive).Select(m => m.Id).ToListAsync();
        var categories = await db.Categories.ToDictionaryAsync(c => c.Name);

        foreach (var city in liveCities)
        {
            if (!await db.Departments.AnyAsync(d => d.MunicipalityId == city))
                foreach (var (name, kinds) in CityDefaults.Departments)
                {
                    var department = new Department { MunicipalityId = city, Name = name };
                    db.Departments.Add(department);
                    foreach (var kind in kinds)
                        db.DepartmentCategories.Add(new DepartmentCategory { MunicipalityId = city, CategoryId = categories[kind].Id, Department = department });
                }

            if (!await db.SlaTargets.AnyAsync(s => s.MunicipalityId == city))
                foreach (var (priority, respond, fix) in CityDefaults.Deadlines)
                    db.SlaTargets.Add(new SlaTarget { MunicipalityId = city, Priority = priority, RespondHours = respond, FixHours = fix });
        }
        await db.SaveChangesAsync();
    }
}
