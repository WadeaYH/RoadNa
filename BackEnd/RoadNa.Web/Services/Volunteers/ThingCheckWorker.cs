using System.Collections.Concurrent;
using System.Threading.Channels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>Between the pages and the worker. What waits is in the database, so nothing is lost when the site stops; this only wakes, stops and remembers who is looking.</summary>
public interface IThingCheckQueue
{
    /// <summary>There is something new to check.</summary>
    void Wake();
    /// <summary>Hangs up on the AI when it is looking at this check now.</summary>
    void Stop(int checkId);
    /// <summary>The page of the owner asked how it goes.</summary>
    void Watch(int offerId);
    /// <summary>Is the owner looking at it now? Then no message is needed.</summary>
    bool Watched(int offerId);
}

public sealed class ThingCheckQueue(TimeProvider clock) : IThingCheckQueue
{
    private static readonly TimeSpan Looking = TimeSpan.FromSeconds(8);   // the page asks every second or two
    private readonly Channel<bool> bell = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly ConcurrentDictionary<int, DateTimeOffset> looks = new();
    private readonly Lock gate = new();
    private (int CheckId, CancellationTokenSource Stop)? running;

    public void Wake() => bell.Writer.TryWrite(true);
    public void Stop(int checkId) { lock (gate) if (running is { } now && now.CheckId == checkId) now.Stop.Cancel(); }

    public void Watch(int offerId)
    {
        var now = clock.GetUtcNow();
        foreach (var old in looks.Where(l => now - l.Value > Looking)) looks.TryRemove(old);
        looks[offerId] = now;
    }
    public bool Watched(int offerId) => looks.TryGetValue(offerId, out var at) && clock.GetUtcNow() - at <= Looking;

    /// <summary>Waits until something new comes, or until it is time to look again.</summary>
    public async Task WaitAsync(TimeSpan atMost, CancellationToken stop)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timer.CancelAfter(atMost);
        try { await bell.Reader.ReadAsync(timer.Token); }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { /* time to look again */ }
    }

    public async Task RunAsync(int checkId, CancellationToken siteStops, Func<CancellationToken, Task> work)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(siteStops);
        lock (gate) running = (checkId, stop);
        try { await work(stop.Token); }
        catch (OperationCanceledException) when (!siteStops.IsCancellationRequested) { /* the resident stopped or changed it */ }
        finally { lock (gate) running = null; }
    }
}

/// <summary>Checks the waiting things one after another, away from the web request: the graphics card answers one question at a time.</summary>
public sealed class ThingCheckWorker(ThingCheckQueue queue, IServiceScopeFactory scopes, TimeProvider clock, ILogger<ThingCheckWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            var failed = new HashSet<int>();   // so one that breaks does not hold up the others
            try
            {
                while (await NextAsync(failed) is int checkId)
                {
                    try { await queue.RunAsync(checkId, stop, cancel => CheckAsync(checkId, cancel)); }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        failed.Add(checkId);
                        logger.LogWarning(ex, "Could not save the check {CheckId} of a thing; will try again.", checkId);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not read the things that wait for their check; will try again.");
            }
            await queue.WaitAsync(TimeSpan.FromSeconds(30), stop);
        }
    }

    private async Task<int?> NextAsync(HashSet<int> failed)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IThingCheckRepository>().NextDueAsync(clock.GetUtcNow().UtcDateTime, failed);
    }

    private async Task CheckAsync(int checkId, CancellationToken cancel)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IThingCheckService>().RunAsync(checkId, cancel);
    }
}
