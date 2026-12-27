using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Live;

/// <summary>Who may keep a live connection: an account that is on, with the sign-in it has now.</summary>
public interface ILiveDoor
{
    Task<bool> IsOpenAsync(int userId, string stamp);
    /// <summary>Closes the connections of accounts that were turned off, and those opened with an older sign-in (before a new password, say).</summary>
    Task CheckAsync();
}

public sealed class LiveDoor(IStaffRepository people, LiveConnections connections) : ILiveDoor
{
    public async Task<bool> IsOpenAsync(int userId, string stamp) =>
        (await people.ListStampsAsync([userId])).TryGetValue(userId, out var now) && now == stamp;

    public async Task CheckAsync()
    {
        var here = connections.People();
        if (here.Count == 0) return;
        var stamps = await people.ListStampsAsync(here);
        foreach (var id in here) connections.Close(id, exceptStamp: stamps.GetValueOrDefault(id));
    }
}

/// <summary>Looks at the open connections twice a minute, so a blocked account hears nothing after a minute at most.</summary>
public sealed class LiveDoorWorker(IServiceScopeFactory scopes, ILogger<LiveDoorWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            await Task.Delay(Wait, stop);
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ILiveDoor>().CheckAsync();
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not check the live connections; will try again.");
            }
        }
    }
}
