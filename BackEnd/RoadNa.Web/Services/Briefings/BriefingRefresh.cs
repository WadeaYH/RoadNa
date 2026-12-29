using System.Collections.Concurrent;
using System.Threading.Channels;

namespace RoadNa.Web.Services.Briefings;

/// <summary>
/// Between the "Refresh" button and the worker: which cities wait for a new analysis now, and whose last try got no answer.
/// Only in memory: when the site stops, the person presses again. How often a city was refreshed today is in the database (BriefingService).
/// </summary>
public interface IBriefingRefresh
{
    /// <summary>False when this city waits already.</summary>
    bool Ask(int cityId);
    bool IsWriting(int cityId);
    /// <summary>True when the last refresh got no answer from the model, so the old analysis stayed.</summary>
    bool Failed(int cityId);
}

public sealed class BriefingRefresh : IBriefingRefresh
{
    private readonly ConcurrentDictionary<int, bool> waiting = new(), failed = new();
    private readonly Channel<int> asked = Channel.CreateUnbounded<int>();

    public bool Ask(int cityId)
    {
        if (!waiting.TryAdd(cityId, true)) return false;
        failed.TryRemove(cityId, out _);
        asked.Writer.TryWrite(cityId);
        return true;
    }

    public bool IsWriting(int cityId) => waiting.ContainsKey(cityId);
    public bool Failed(int cityId) => failed.ContainsKey(cityId);

    /// <summary>The next city to write now, or null.</summary>
    public int? Next() => asked.Reader.TryRead(out var cityId) ? cityId : null;

    public void Done(int cityId, bool written)
    {
        if (!written) failed[cityId] = true;
        waiting.TryRemove(cityId, out _);
    }

    /// <summary>Waits until somebody asks, or until it is time to look by itself.</summary>
    public async Task WaitAsync(TimeSpan atMost, CancellationToken stop)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timer.CancelAfter(atMost);
        try { await asked.Reader.WaitToReadAsync(timer.Token); }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { /* time to look */ }
    }
}
