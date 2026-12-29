using System.Threading.Channels;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.AiCards;

/// <summary>Between the pages and the worker. What waits is in the database, so nothing is lost when the site stops; this only wakes the worker.</summary>
public interface IReportCardQueue
{
    void Wake();
}

public sealed class ReportCardQueue : IReportCardQueue
{
    private readonly Channel<bool> bell = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Wake() => bell.Writer.TryWrite(true);

    /// <summary>Waits until something new comes, or until it is time to look again.</summary>
    public async Task WaitAsync(TimeSpan atMost, CancellationToken stop)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timer.CancelAfter(atMost);
        try { await bell.Reader.ReadAsync(timer.Token); }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { /* time to look again */ }
    }
}

/// <summary>Writes the waiting report cards one after another, and then the sentences for the crews, away from the web request: the graphics card answers one question at a time.</summary>
public sealed class ReportCardWorker(ReportCardQueue queue, IServiceScopeFactory scopes, TimeProvider clock, ILogger<ReportCardWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            var failed = new HashSet<int>();   // so one that breaks does not hold up the others
            var tried = new HashSet<int>();
            try
            {
                while (true)
                {
                    if (await NextAsync(failed) is not int cardId)
                    {
                        // A reviewer waits for a card, a crew has all it needs without the sentence: so one sentence, and then a look for new reports again.
                        if (!await WriteJobLineAsync(tried, stop)) break;
                        continue;
                    }
                    try
                    {
                        using var scope = scopes.CreateScope();
                        await scope.ServiceProvider.GetRequiredService<IReportCardService>().RunAsync(cardId, stop);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        failed.Add(cardId);
                        logger.LogWarning(ex, "Could not save the AI card {CardId}; will try again.", cardId);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not read the reports that wait for their AI card; will try again.");
            }
            await queue.WaitAsync(TimeSpan.FromSeconds(30), stop);
        }
    }

    private async Task<bool> WriteJobLineAsync(HashSet<int> tried, CancellationToken stop)
    {
        using var scope = scopes.CreateScope();
        var lines = scope.ServiceProvider.GetRequiredService<IJobLineService>();
        if (await lines.NextDueAsync(tried) is not int reportId) return false;
        tried.Add(reportId);
        try { await lines.RunAsync(reportId, stop); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not save the sentence for the crew of report {ReportId}; will try again.", reportId);
        }
        return true;
    }

    private async Task<int?> NextAsync(HashSet<int> failed)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAiCardRepository>().NextReportDueAsync(clock.GetUtcNow().UtcDateTime, failed);
    }
}
