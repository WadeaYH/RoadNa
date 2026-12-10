namespace RoadNa.Web.Data.Seed;

/// <summary>
/// One piece of starting data (the cities, the categories...). Each seeder does one job and can be run
/// again safely: it only adds what is missing. To add more starting data, write a new seeder and
/// register it in <see cref="SeedModule"/>; nothing else changes.
/// </summary>
public interface ISeeder
{
    Task SeedAsync(ApplicationDbContext db);
}
