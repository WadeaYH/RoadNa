using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Notifications;

/// <summary>Every minute, city by city: tells supervisors about jobs that became late, then sends the emails that wait. Last, it removes the email codes of sign up that are older than a day.</summary>
public sealed class StaffNoticeWorker(IServiceScopeFactory scopes, ILogger<StaffNoticeWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Wait = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        // A short pause so the web app finishes starting (migrations, seeders) first.
        await Task.Delay(TimeSpan.FromSeconds(10), stop);
        while (!stop.IsCancellationRequested)
        {
            foreach (var cityId in await ListCitiesAsync())
            {
                await TryAsync(cityId, "look for late jobs", s => s.GetRequiredService<ILateJobService>().TellAsync(cityId));
                await TryAsync(cityId, "send the staff emails", s => s.GetRequiredService<IStaffEmailService>().SendWaitingAsync(cityId));
            }
            await TryAsync(null, "remove old sign up codes", s => s.GetRequiredService<ISignUpCodeService>().RemoveOldAsync());
            await Task.Delay(Wait, stop);
        }
    }

    private async Task<List<int>> ListCitiesAsync()
    {
        var cities = new List<int>();
        await TryAsync(null, "read the cities", async s =>
        {
            cities = (await s.GetRequiredService<IRepository<Municipality>>().ListAsync(c => c.Status == Statuses.MunicipalityLive)).Select(c => c.Id).ToList();
            return 0;
        });
        return cities;
    }

    // One scope for each piece of work, inside its city, so the city filter keeps other cities' rows out. A failure waits for the next minute.
    private async Task TryAsync(int? cityId, string what, Func<IServiceProvider, Task<int>> work)
    {
        try
        {
            using var scope = scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<ActingCity>().Id = cityId;
            var done = await work(scope.ServiceProvider);
            if (done > 0) logger.LogInformation("City {CityId}, {What}: {Count}.", cityId, what, done);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not {What} (city {CityId}); will try again.", what, cityId);
        }
    }
}
