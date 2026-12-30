using System.Collections.Concurrent;
using System.Threading.Channels;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>What the manager reads while the AI has not judged everybody yet: it is looking, or it does not answer.</summary>
public enum AdFitWait { None, Looking, NoAnswer }

/// <summary>
/// Between the pages and <see cref="AdFitWorker"/>: wakes it, and remembers since when an ad waits. It is only in memory. What must be judged is worked out
/// from the database each time, so nothing is lost when the site stops.
/// </summary>
public interface IAdFitSignal
{
    /// <summary>There is something new to judge.</summary>
    void Wake();
    /// <summary>A page shows this ad. <paramref name="waits"/>: is there somebody the AI has not judged yet?</summary>
    AdFitWait Look(int adId, bool waits);
    /// <summary>The AI answered something.</summary>
    void Answered();
}

public sealed class AdFitSignal(TimeProvider clock) : IAdFitSignal
{
    /// <summary>After so long without any answer the page says that the AI is not answering.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(1);

    private readonly Channel<bool> bell = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly ConcurrentDictionary<int, DateTimeOffset> since = new();
    private long lastAnswer = DateTimeOffset.MinValue.UtcTicks;

    public void Wake() => bell.Writer.TryWrite(true);
    public void Answered() => Interlocked.Exchange(ref lastAnswer, clock.GetUtcNow().UtcTicks);

    public AdFitWait Look(int adId, bool waits)
    {
        if (!waits) { since.TryRemove(adId, out _); return AdFitWait.None; }
        var now = clock.GetUtcNow();
        if (since.TryAdd(adId, now)) Wake();   // somebody new since the last look: no need to wait for the next round
        var from = Math.Max(since.GetValueOrDefault(adId, now).UtcTicks, Interlocked.Read(ref lastAnswer));
        return now.UtcTicks - from >= Patience.Ticks ? AdFitWait.NoAnswer : AdFitWait.Looking;
    }

    /// <summary>Waits until something new comes, or until it is time to look again.</summary>
    public async Task WaitAsync(TimeSpan atMost, CancellationToken stop)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timer.CancelAfter(atMost);
        try { await bell.Reader.ReadAsync(timer.Token); }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { /* time to look again */ }
    }
}
