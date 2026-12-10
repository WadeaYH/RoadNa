using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Seed;

/// <summary>
/// The six problem types on the "new report" screen. They are shared by every city; each city decides
/// which department fixes which one (see <see cref="CityDefaultsSeeder"/>).
/// </summary>
public sealed class CategorySeeder : ISeeder
{
    public static readonly (string Name, string Keywords)[] Categories =
    [
        ("Roads & Potholes", "pothole,asphalt,crack,road,pavement"),
        ("Lights & Signals", "streetlight,lamp,dark,traffic light,signal"),
        ("Rubbish & Debris", "rubbish,trash,bin,garbage,glass,debris"),
        ("Parks & Trees", "tree,branch,park,grass,bench"),
        ("Water & Drains", "drain,flood,sewer,water,leak,manhole"),
        ("Sidewalks & Signs", "sidewalk,curb,ramp,sign,bike lane"),
    ];

    public async Task SeedAsync(ApplicationDbContext db)
    {
        var existing = await db.Categories.Select(c => c.Name).ToListAsync();
        var missing = Categories.Where(c => !existing.Contains(c.Name))
            .Select(c => new Category { Name = c.Name, Keywords = c.Keywords });
        db.Categories.AddRange(missing);
        await db.SaveChangesAsync();
    }
}
