using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Data.Seed;

/// <summary>Runs every registered seeder, in the order they were registered.</summary>
public sealed class DatabaseSeeder(ApplicationDbContext db, IEnumerable<ISeeder> seeders)
{
    public async Task RunAsync()
    {
        foreach (var seeder in seeders)
            await seeder.SeedAsync(db);
    }
}

/// <summary>
/// Registers the seeders. The ORDER matters: cities first, because the others hang from a city.
/// </summary>
public sealed class SeedModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ISeeder, MunicipalitySeeder>();
        services.AddScoped<ISeeder, CategorySeeder>();
        services.AddScoped<ISeeder, CityDefaultsSeeder>();
        services.AddScoped<ISeeder, IrbidPlacesSeeder>();
        services.AddScoped<ISeeder, TestUserSeeder>();
        services.AddScoped<ISeeder, TestReportSeeder>();
        services.AddScoped<DatabaseSeeder>();
    }
}
