using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Briefings;

/// <summary>
/// Keeps every live city's daily analysis fresh. It looks every five minutes and writes the ones that are a day old, one city after the other,
/// so the local model never has two jobs from here. Pages only read what is saved: they never wait for the model.
/// </summary>
public sealed class BriefingWorker(IServiceScopeFactory scopes, ILogger<BriefingWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        // A short pause so the web app finishes starting (migrations, seeders) first.
        await Task.Delay(TimeSpan.FromSeconds(5), stop);
        while (!stop.IsCancellationRequested)
        {
            foreach (var cityId in await ListCitiesAsync()) await TryWriteAsync(cityId, stop);
            await Task.Delay(Wait, stop);
        }
    }

    private async Task<List<int>> ListCitiesAsync()
    {
        try
        {
            using var scope = scopes.CreateScope();
            var cities = await scope.ServiceProvider.GetRequiredService<IRepository<Municipality>>().ListAsync(c => c.Status == Statuses.MunicipalityLive);
            return cities.Select(c => c.Id).ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the cities for the daily analysis; will try again.");
            return [];
        }
    }

    private async Task TryWriteAsync(int cityId, CancellationToken stop)
    {
        try
        {
            // One scope per city, working inside that city, so the city filter keeps other cities' rows out.
            using var scope = scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<ActingCity>().Id = cityId;
            var briefings = scope.ServiceProvider.GetRequiredService<IBriefingService>();
            if (!await briefings.IsDueAsync(cityId)) return;
            await briefings.WriteAsync(cityId, stop);
            logger.LogInformation("The daily analysis of city {CityId} is written.", cityId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not write the daily analysis of city {CityId}; will try again.", cityId);
        }
    }
}
