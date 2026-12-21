using RoadNa.Web.Data.Entities;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.AiDocuments;

/// <summary>The result of trying to tell the AI service about a change. The change itself is already saved either way.</summary>
public sealed record SyncOutcome(bool Synced)
{
    public string Message => Synced ? "The AI service has the change." : "Saved. The AI service is not answering, so it will get this when it is back (or press Sync now).";
}

/// <summary>Where the AI service stands compared with the database, for the page.</summary>
public sealed record SyncStatus(bool Online, IReadOnlyDictionary<int, bool> InSync, int NotInDatabase, int Waiting);

/// <summary>
/// Keeps the AI service's copy in step with the database. The database is the truth; the AI service gets a copy of the
/// active documents. A failed push never fails the save: it only remembers that a sync is due.
/// </summary>
public interface IAiDocumentSync
{
    /// <summary>After a document was added or changed: sends it when it is active, takes it away when it is blocked.</summary>
    Task<SyncOutcome> PushAsync(int documentId);
    /// <summary>After a document was deleted.</summary>
    Task<SyncOutcome> RemoveAsync(int documentId);
    /// <summary>Makes the AI service hold exactly the active documents (Sync now, web app start, retry).</summary>
    Task<SyncOutcome> SyncAllAsync();
    /// <summary>Asks the AI service what it holds and compares.</summary>
    Task<SyncStatus> GetStatusAsync();
}

/// <summary>Remembers that the AI service may be behind. One for the whole web app.</summary>
public sealed class AiDocumentSyncState
{
    private volatile bool due = true;   // true at start: the first thing the web app does is a full sync
    public bool Due { get => due; set => due = value; }
}

public sealed class AiDocumentSync(IAiDocumentRepository documents, IAiDocumentClient client, AiDocumentSyncState state) : IAiDocumentSync
{
    public static string VersionOf(AiDocument document) => document.UpdatedAt.Ticks.ToString();

    public static AiDocumentPush ToPush(AiDocument d) =>
        new(d.Id, d.Title, d.Cities.Select(c => c.MunicipalityId).Order().ToList(), d.Roles.Select(r => r.Role).OrderBy(r => r).ToList(), d.ExtractedText, VersionOf(d));

    public async Task<SyncOutcome> PushAsync(int documentId)
    {
        var document = await documents.GetWithRolesAsync(documentId);
        if (document is null) return await RemoveAsync(documentId);

        // A blocked document is simply not there for the AI.
        var done = document.Status == Infrastructure.Statuses.AiDocumentStatus.Active
            ? await client.PutAsync(ToPush(document))
            : await client.DeleteAsync(documentId);
        return Finish(done);
    }

    public async Task<SyncOutcome> RemoveAsync(int documentId) => Finish(await client.DeleteAsync(documentId));

    public async Task<SyncOutcome> SyncAllAsync()
    {
        var active = await documents.ListActiveWithRolesAsync();
        var done = await client.ReplaceAllAsync(active.Select(ToPush).ToList());
        state.Due = !done;
        return new SyncOutcome(done);
    }

    public async Task<SyncStatus> GetStatusAsync()
    {
        var held = await client.ListAsync();
        var all = await documents.ListAsync();
        if (held is null) return new SyncStatus(false, all.ToDictionary(d => d.Id, _ => false), 0, all.Count(d => d.Status == Infrastructure.Statuses.AiDocumentStatus.Active));

        var heldVersions = held.ToDictionary(h => h.Id, h => h.Version);
        // A blocked document is in step when the AI service does NOT hold it; an active one when it holds the same version.
        var inSync = all.ToDictionary(d => d.Id, d => d.Status == Infrastructure.Statuses.AiDocumentStatus.Active
            ? heldVersions.TryGetValue(d.Id, out var version) && version == VersionOf(d)
            : !heldVersions.ContainsKey(d.Id));
        var known = all.Select(d => d.Id).ToHashSet();
        var extra = held.Count(h => !known.Contains(h.Id));
        return new SyncStatus(true, inSync, extra, inSync.Values.Count(ok => !ok) + extra);
    }

    private SyncOutcome Finish(bool done)
    {
        if (!done) state.Due = true;
        return new SyncOutcome(done);
    }
}
