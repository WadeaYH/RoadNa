using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.ForYou;

namespace RoadNa.Web.Services.Briefings;

/// <summary>
/// Writes every live city's daily analysis at 6:00 am in Jordan, before the shift, or when the site starts if it was off at that time.
/// It also looks every five minutes, to try again when the model was not available, and at once when somebody presses "Refresh". One city after the other,
/// so the local model never has two jobs from here. Pages only read what is saved: they never wait for the model.
/// </summary>
public sealed class BriefingWorker(BriefingRefresh refresh, IServiceScopeFactory scopes, TimeProvider clock, ILogger<BriefingWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        // A short pause so the web app finishes starting (migrations, seeders) first.
        await Task.Delay(TimeSpan.FromSeconds(5), stop);
        while (!stop.IsCancellationRequested)
        {
            await RefreshAsync(stop);
            foreach (var cityId in await ListCitiesAsync())
            {
                await TryWriteAsync(cityId, stop);
                await TryForYouAsync(cityId, stop);
            }
            await refresh.WaitAsync(NextLook(clock.GetUtcNow().UtcDateTime), stop);
        }
    }

    /// <summary>Five minutes, or less when 6:00 am comes first.</summary>
    public static TimeSpan NextLook(DateTime now)
    {
        var untilMorning = BriefingService.NextMorning(now) - now;
        return untilMorning < Wait ? untilMorning : Wait;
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

    /// <summary>The cities whose manager pressed "Refresh". Without an answer from the model the old analysis stays, and the press does not count.</summary>
    private async Task RefreshAsync(CancellationToken stop)
    {
        while (refresh.Next() is int cityId)
        {
            var written = false;
            try
            {
                using var scope = scopes.CreateScope();
                scope.ServiceProvider.GetRequiredService<ActingCity>().Id = cityId;
                written = await scope.ServiceProvider.GetRequiredService<IBriefingService>().WriteAsync(cityId, stop, onlyByModel: true);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not refresh the daily analysis of city {CityId}.", cityId);
            }
            finally { refresh.Done(cityId, written); }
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

    /// <summary>"For you": once a week, everybody's own three cards. It never touches the daily analysis.</summary>
    private async Task TryForYouAsync(int cityId, CancellationToken stop)
    {
        try
        {
            using var scope = scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<ActingCity>().Id = cityId;
            await scope.ServiceProvider.GetRequiredService<IForYouService>().ChooseWeekAsync(cityId, stop);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not choose the For you cards of city {CityId}; will try again.", cityId);
        }
    }
}
