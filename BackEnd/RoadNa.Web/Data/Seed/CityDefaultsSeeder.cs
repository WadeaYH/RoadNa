using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Data.Seed;

/// <summary>
/// What every live city starts with: five departments, which department fixes which category,
/// and the response and repair times promised for each priority. A city can change all of it later.
/// </summary>
public sealed class CityDefaultsSeeder : ISeeder
{
    // Department name -> the categories it fixes.
    private static readonly (string Department, string[] Categories)[] Departments =
    [
        ("Roads Department", ["Roads & Potholes", "Sidewalks & Signs"]),
        ("Lighting Division", ["Lights & Signals"]),
        ("Sanitation Department", ["Rubbish & Debris"]),
        ("Parks Department", ["Parks & Trees"]),
        ("Drainage & Water Authority", ["Water & Drains"]),
    ];

    // Priority -> (hours to respond, hours to fix).
    private static readonly (string Priority, short Respond, short Fix)[] Promises =
    [
        (Statuses.ReportPriority.Critical, 1, 4),
        (Statuses.ReportPriority.High, 4, 72),
        (Statuses.ReportPriority.Medium, 24, 168),
        (Statuses.ReportPriority.Low, 48, 336),
    ];

    public async Task SeedAsync(ApplicationDbContext db)
    {
        var liveCities = await db.Municipalities.Where(m => m.Status == Statuses.MunicipalityLive).ToListAsync();
        var categories = await db.Categories.ToDictionaryAsync(c => c.Name);

        foreach (var city in liveCities)
        {
            await AddDepartmentsAsync(db, city, categories);
            await AddPromisesAsync(db, city);
        }
    }

    private static async Task AddDepartmentsAsync(ApplicationDbContext db, Municipality city, Dictionary<string, Category> categories)
    {
        var existing = await db.Departments.Where(d => d.MunicipalityId == city.Id).ToListAsync();

        foreach (var (name, categoryNames) in Departments)
        {
            var department = existing.FirstOrDefault(d => d.Name == name);
            if (department is null)
            {
                department = new Department { MunicipalityId = city.Id, Name = name };
                db.Departments.Add(department);
                await db.SaveChangesAsync(); // gives the department its Id
            }

            foreach (var categoryName in categoryNames)
            {
                var category = categories[categoryName];
                var routed = await db.DepartmentCategories.AnyAsync(x => x.MunicipalityId == city.Id && x.CategoryId == category.Id);
                if (!routed)
                    db.DepartmentCategories.Add(new DepartmentCategory { MunicipalityId = city.Id, CategoryId = category.Id, DepartmentId = department.Id });
            }
        }
        await db.SaveChangesAsync();
    }

    private static async Task AddPromisesAsync(ApplicationDbContext db, Municipality city)
    {
        var have = await db.SlaTargets.Where(s => s.MunicipalityId == city.Id).Select(s => s.Priority).ToListAsync();
        foreach (var (priority, respond, fix) in Promises.Where(p => !have.Contains(p.Priority)))
            db.SlaTargets.Add(new SlaTarget { MunicipalityId = city.Id, Priority = priority, RespondHours = respond, FixHours = fix });
        await db.SaveChangesAsync();
    }
}
