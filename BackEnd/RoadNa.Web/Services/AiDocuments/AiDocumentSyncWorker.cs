namespace RoadNa.Web.Services.AiDocuments;

/// <summary>
/// Runs in the background for as long as the web app runs: at start, and every half minute after a push failed,
/// it makes the AI service hold the active documents again. When nothing is due it does nothing.
/// </summary>
public sealed class AiDocumentSyncWorker(IServiceScopeFactory scopes, AiDocumentSyncState state, ILogger<AiDocumentSyncWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        // A short pause so the web app finishes starting (migrations, seeders) before the first sync.
        await Task.Delay(TimeSpan.FromSeconds(3), stop);
        while (!stop.IsCancellationRequested)
        {
            if (state.Due) await TrySyncAsync();
            await Task.Delay(Wait, stop);
        }
    }

    private async Task TrySyncAsync()
    {
        try
        {
            using var scope = scopes.CreateScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<IAiDocumentSync>().SyncAllAsync();
            if (outcome.Synced) logger.LogInformation("AI documents are in step with the AI service.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not sync the AI documents; will try again.");
        }
    }
}
