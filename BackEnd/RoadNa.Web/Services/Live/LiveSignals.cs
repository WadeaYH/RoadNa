using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;

namespace RoadNa.Web.Services.Live;

/// <summary>What the server says to an open page: which jobs have something new, and that the bell may have changed.
/// Never words, names or photos: the page reads those through its own address, with the same check as always.</summary>
public sealed record LiveNews(IReadOnlyCollection<int> Jobs, bool Bell);

/// <summary>The rest of the site says here that something is new for somebody. Nothing waits for it and nothing fails because of it.
/// Say it only after the save, or the page looks too early.</summary>
public interface ILiveSignals
{
    /// <summary>The number on these people's bell may have changed (<see cref="Repositories.UnitOfWork"/> says it for every message).</summary>
    void Bell(IEnumerable<int> userIds);
    /// <summary>This job has a new message, a removed photo or a new "read by". Only for people who may read them.</summary>
    void Job(int orderId, IEnumerable<int> readerIds);
    /// <summary>The person signed out: their connections close. A page where they are still signed in connects again by itself.</summary>
    void SignedOut(int userId);
}

/// <summary>Sends the signals. What comes within a quarter of a second goes to a person as one piece of news.</summary>
public sealed class LiveSignals(IHubContext<LiveHub> hub, LiveConnections connections, ILogger<LiveSignals> logger) : BackgroundService, ILiveSignals
{
    private static readonly TimeSpan Together = TimeSpan.FromMilliseconds(250), Longest = TimeSpan.FromSeconds(5);
    private readonly Channel<(int UserId, int? Job)> waiting = Channel.CreateUnbounded<(int, int?)>(new UnboundedChannelOptions { SingleReader = true });

    public void Bell(IEnumerable<int> userIds) => Add(userIds, null);
    public void Job(int orderId, IEnumerable<int> readerIds) => Add(readerIds, orderId);
    public void SignedOut(int userId) => connections.Close(userId);

    private void Add(IEnumerable<int> userIds, int? job)
    {
        foreach (var id in userIds.Distinct().Where(connections.IsHere)) waiting.Writer.TryWrite((id, job));
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (await waiting.Reader.WaitToReadAsync(stop))
        {
            await Task.Delay(Together, stop);
            var signals = new List<(int UserId, int? Job)>();
            while (waiting.Reader.TryRead(out var one)) signals.Add(one);
            try
            {
                // One slow phone must not hold back the others for long.
                await Task.WhenAll(Pack(signals).Select(p => hub.Clients.User(p.UserId.ToString()).SendAsync("news", p.News, stop))).WaitAsync(Longest, stop);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stop.IsCancellationRequested)
            {
                logger.LogDebug(ex, "Some live news was not sent. The page asks again when it connects.");
            }
        }
    }

    /// <summary>One piece of news for each person.</summary>
    public static IEnumerable<(int UserId, LiveNews News)> Pack(IEnumerable<(int UserId, int? Job)> signals) =>
        signals.GroupBy(s => s.UserId).Select(g => (g.Key, new LiveNews(g.Where(s => s.Job is not null).Select(s => s.Job!.Value).Distinct().ToList(), g.Any(s => s.Job is null))));
}
