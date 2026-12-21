using RoadNa.Web.Services.AiDocuments;

namespace RoadNa.Tests.Services;

/// <summary>A pretend AI service for documents. Set <see cref="Online"/> to false to act like a service that is switched off.</summary>
public sealed class FakeAiDocumentClient : IAiDocumentClient
{
    public bool Online { get; set; } = true;

    /// <summary>What the pretend service holds right now, by document id.</summary>
    public Dictionary<int, AiDocumentPush> Held { get; } = [];

    public Task<bool> PutAsync(AiDocumentPush document, CancellationToken cancel = default)
    {
        if (!Online) return Task.FromResult(false);
        Held[document.Id] = document;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancel = default)
    {
        if (!Online) return Task.FromResult(false);
        Held.Remove(id);
        return Task.FromResult(true);
    }

    public Task<bool> ReplaceAllAsync(IReadOnlyList<AiDocumentPush> documents, CancellationToken cancel = default)
    {
        if (!Online) return Task.FromResult(false);
        Held.Clear();
        foreach (var d in documents) Held[d.Id] = d;
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<AiDocumentInfo>?> ListAsync(CancellationToken cancel = default) =>
        Task.FromResult<IReadOnlyList<AiDocumentInfo>?>(Online ? Held.Values.Select(d => new AiDocumentInfo(d.Id, d.Title, d.Version)).ToList() : null);
}
