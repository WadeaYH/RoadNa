using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Health;

public sealed record HealthReport(bool DatabaseReachable, int Municipalities, int LiveMunicipalities, string? Error);

/// <summary>Answers "is the database connected, and is it set up?" for the /health page.</summary>
public sealed class DatabaseHealthService(ApplicationDbContext db)
{
    public async Task<HealthReport> CheckAsync(CancellationToken cancel = default)
    {
        try
        {
            if (!await db.Database.CanConnectAsync(cancel))
                return new HealthReport(false, 0, 0, "The database does not answer. Check DB_CONNECTION in .env and that SQL Server is running.");

            var total = await db.Municipalities.CountAsync(cancel);
            var live = await db.Municipalities.CountAsync(m => m.Status == Statuses.MunicipalityLive, cancel);
            return new HealthReport(true, total, live, null);
        }
        catch (Exception ex)
        {
            return new HealthReport(false, 0, 0, ex.Message);
        }
    }
}

public sealed class HealthModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration) =>
        services.AddScoped<DatabaseHealthService>();
}
