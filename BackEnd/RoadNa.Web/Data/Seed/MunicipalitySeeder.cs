using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Data.Seed;

/// <summary>
/// The 12 cities the frontend already knows (FrontEnd/shared/tenants.js). Only adds the ones that are missing.
/// Only Irbid is open: the super admin opens the others (Services/Cities/CitySetupService.cs).
/// </summary>
public sealed class MunicipalitySeeder : ISeeder
{
    private static readonly (string Code, string Name, string NameAr, string Status)[] Cities =
    [
        ("IR", "Greater Irbid Municipality", "بلدية إربد الكبرى", Statuses.MunicipalityLive),
        ("AM", "Greater Amman Municipality", "أمانة عمّان الكبرى", Statuses.MunicipalitySetup),
        ("ZA", "Greater Zarqa Municipality", "بلدية الزرقاء الكبرى", Statuses.MunicipalitySetup),
        ("AQ", "Aqaba (ASEZA)", "سلطة منطقة العقبة الاقتصادية", Statuses.MunicipalitySetup),
        ("SA", "Greater Salt Municipality", "بلدية السلط الكبرى", Statuses.MunicipalitySetup),
        ("MA", "Greater Madaba Municipality", "بلدية مادبا الكبرى", Statuses.MunicipalitySetup),
        ("JE", "Greater Jerash Municipality", "بلدية جرش الكبرى", Statuses.MunicipalitySetup),
        ("AJ", "Greater Ajloun Municipality", "بلدية عجلون الكبرى", Statuses.MunicipalitySetup),
        ("MF", "Greater Mafraq Municipality", "بلدية المفرق الكبرى", Statuses.MunicipalitySetup),
        ("KA", "Greater Karak Municipality", "بلدية الكرك الكبرى", Statuses.MunicipalitySetup),
        ("TF", "Greater Tafilah Municipality", "بلدية الطفيلة الكبرى", Statuses.MunicipalitySetup),
        ("MN", "Greater Ma’an Municipality", "بلدية معان الكبرى", Statuses.MunicipalitySetup),
    ];

    public async Task SeedAsync(ApplicationDbContext db)
    {
        var existing = await db.Municipalities.Select(m => m.Code).ToListAsync();
        var missing = Cities.Where(c => !existing.Contains(c.Code))
            .Select(c => new Municipality { Code = c.Code, Name = c.Name, NameAr = c.NameAr, Status = c.Status });
        db.Municipalities.AddRange(missing);
        await db.SaveChangesAsync();
    }
}
