using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>
/// Every minute, and at once after a new ad (<see cref="AdFitSignal"/>), city by city: lets the AI judge the new skills and things for the open ads.
/// When it is off, it is asked again after five minutes; the suggestions work without it. Before that, things offered for an ad that is over become normal offers again.
/// </summary>
public sealed class AdFitWorker(AdFitSignal signal, IServiceScopeFactory scopes, ILogger<AdFitWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(1), Off = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        // A short pause so the web app finishes starting (migrations, seeders) first.
        await Task.Delay(TimeSpan.FromSeconds(15), stop);
        while (!stop.IsCancellationRequested) await signal.WaitAsync(await RoundAsync(stop) ? Wait : Off, stop);
    }

    private async Task<bool> RoundAsync(CancellationToken stop)
    {
        var answers = true;
        try
        {
            foreach (var cityId in await CitiesAsync())
            {
                // One scope for each city, inside it, so the city filter keeps other cities' rows out.
                using var scope = scopes.CreateScope();
                scope.ServiceProvider.GetRequiredService<ActingCity>().Id = cityId;
                await scope.ServiceProvider.GetRequiredService<IAdPlaces>().FreeThingsOfOldAdsAsync(cityId);
                // An AI that is off is not asked again for the other cities in this round.
                if (answers) answers = await scope.ServiceProvider.GetRequiredService<IAdMatchService>().JudgeAsync(cityId, stop);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not judge the skills and things for the open ads; will try again.");
        }
        return answers;
    }

    private async Task<List<int>> CitiesAsync()
    {
        using var scope = scopes.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IRepository<Municipality>>().ListAsync(c => c.Status == Statuses.MunicipalityStatus.Live)).Select(c => c.Id).ToList();
    }
}
