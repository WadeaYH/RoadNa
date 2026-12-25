using System.Collections.Concurrent;
using System.Threading.Channels;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Ai;

/// <summary>Where a saved question waits for its answer.</summary>
public interface IChatQueue
{
    void Add(int messageId, int cityId);
    /// <summary>Hangs up on the AI. Nothing happens when this question is not being answered here.</summary>
    void Stop(int messageId);
}

public sealed class ChatQueue : IChatQueue
{
    private readonly Channel<(int MessageId, int CityId)> waiting = Channel.CreateUnbounded<(int, int)>();
    private readonly ConcurrentDictionary<int, CancellationTokenSource> running = new();

    public ChannelReader<(int MessageId, int CityId)> Waiting => waiting.Reader;

    public void Add(int messageId, int cityId) => waiting.Writer.TryWrite((messageId, cityId));

    public void Stop(int messageId)
    {
        if (running.TryGetValue(messageId, out var stop)) try { stop.Cancel(); } catch (ObjectDisposedException) { /* it just finished */ }
    }

    public CancellationTokenSource Start(int messageId, CancellationToken siteStops) =>
        running[messageId] = CancellationTokenSource.CreateLinkedTokenSource(siteStops);

    public void End(int messageId, CancellationTokenSource stop)
    {
        running.TryRemove(new(messageId, stop));   // not the one of the same question asked again
        stop.Dispose();
    }
}

/// <summary>
/// Answers the saved questions away from the web request, so a person can leave the page and find the answer later.
/// Each person has one question at a time, so everybody's question starts at once. It also really deletes the chats whose Undo is over.
/// </summary>
public sealed class ChatWorker(ChatQueue queue, IServiceScopeFactory scopes, ILogger<ChatWorker> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stop) => Task.WhenAll(AnswerAsync(stop), CleanAsync(stop));

    private async Task AnswerAsync(CancellationToken stop)
    {
        await foreach (var (messageId, cityId) in queue.Waiting.ReadAllAsync(stop)) _ = AnswerOneAsync(messageId, cityId, stop);
    }

    private async Task AnswerOneAsync(int messageId, int cityId, CancellationToken stop)
    {
        var stopped = queue.Start(messageId, stop);
        try
        {
            using var scope = scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<ActingCity>().Id = cityId;   // the city filters count here too
            await scope.ServiceProvider.GetRequiredService<IChatService>().AnswerAsync(messageId, stopped.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not save the answer to AI question {MessageId}.", messageId);   // the words of a chat are never logged
        }
        finally
        {
            queue.End(messageId, stopped);
        }
    }

    private async Task CleanAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMinutes(1), stop);
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IChatService>().CleanUpAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not clean up the deleted AI chats; will try again.");
            }
        }
    }
}
