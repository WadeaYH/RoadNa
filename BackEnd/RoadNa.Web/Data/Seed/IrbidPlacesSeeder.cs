using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Services.Cities;

namespace RoadNa.Web.Data.Seed;

/// <summary>
/// Greater Irbid is the city with sample data in the frontend, so it also gets its districts, its depot and its border.
/// The positions are the ones the frontend map uses (FrontEnd/shared/tenants.js and ops-data.js).
/// </summary>
public sealed class IrbidPlacesSeeder : ISeeder
{
    private const string IrbidCode = "IR";

    private static readonly (string Name, decimal Lat, decimal Lng)[] Areas =
    [
        ("Bayt Ras", 32.571m, 35.843m),
        ("Downtown", 32.5565m, 35.851m),
        ("Al-Nuzha", 32.540m, 35.853m),
        ("Al-Andalus", 32.549m, 35.871m),
        ("Al-Manara", 32.552m, 35.844m),
        ("Irbid Camp", 32.5585m, 35.8478m),
    ];

    public async Task SeedAsync(ApplicationDbContext db)
    {
        var irbid = await db.Municipalities.FirstOrDefaultAsync(m => m.Code == IrbidCode);
        if (irbid is null) return;

        var haveAreas = await db.Areas.Where(a => a.MunicipalityId == irbid.Id).Select(a => a.Name).ToListAsync();
        foreach (var (name, lat, lng) in Areas.Where(a => !haveAreas.Contains(a.Name)))
            db.Areas.Add(new Area { MunicipalityId = irbid.Id, Name = name, CenterLat = lat, CenterLng = lng });

        if (!await db.Depots.AnyAsync(d => d.MunicipalityId == irbid.Id))
            db.Depots.Add(new Depot { MunicipalityId = irbid.Id, Name = "Irbid Central Depot", Lat = 32.5547m, Lng = 35.8566m });

        // Until the super admin gives Irbid its own border, it is the governorate's. A border that is there is never touched.
        if (irbid.Boundary is null && CityOutlines.Find(IrbidCode) is { } outline)
        {
            irbid.Boundary = outline.Border;
            irbid.BorderSource = outline.Source;
        }

        await db.SaveChangesAsync();
    }
}
