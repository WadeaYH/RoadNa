using System.Net;
using System.Net.Http.Json;
using RoadNa.Web.Services.Ai;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure.Options;

namespace RoadNa.Web.Services.AiDocuments;

/// <summary>One document as the AI service wants it. <see cref="Version"/> changes every time the document does, so both sides can tell if they agree.</summary>
/// <see cref="MunicipalityIds"/> empty = every city.
public sealed record AiDocumentPush(int Id, string Title, IReadOnlyList<int> MunicipalityIds, IReadOnlyList<string> Roles, string Text, string Version);

/// <summary>What the AI service says it holds for one document.</summary>
public sealed record AiDocumentInfo(int Id, string Title, string Version);

/// <summary>
/// The door to the document part of the AI service. A method answers false (or null) when the service is off, slow or refuses,
/// so saving a document in the web app never depends on the AI service being up.
/// </summary>
public interface IAiDocumentClient
{
    /// <summary>Gives the service one document (adds it or replaces it).</summary>
    Task<bool> PutAsync(AiDocumentPush document, CancellationToken cancel = default);
    /// <summary>Takes one document away. A document the service never had counts as done.</summary>
    Task<bool> DeleteAsync(int id, CancellationToken cancel = default);
    /// <summary>Makes the service hold exactly these documents (anything else it had is dropped).</summary>
    Task<bool> ReplaceAllAsync(IReadOnlyList<AiDocumentPush> documents, CancellationToken cancel = default);
    /// <summary>What the service holds right now, or null when it cannot be reached.</summary>
    Task<IReadOnlyList<AiDocumentInfo>?> ListAsync(CancellationToken cancel = default);
}

public sealed class HttpAiDocumentClient(HttpClient http, IOptions<AiServiceOptions> options, ILogger<HttpAiDocumentClient> logger) : IAiDocumentClient
{
    private static readonly TimeSpan ListLimit = TimeSpan.FromSeconds(3);

    // The AI service embeds every passage with a local model (about 0.4 s a passage on a normal CPU), so the largest
    // file allowed (600,000 characters, about 800 passages) can take several minutes. Passages it has seen before are cached.
    private static readonly TimeSpan IndexLimit = TimeSpan.FromMinutes(10);

    public Task<bool> PutAsync(AiDocumentPush document, CancellationToken cancel = default) =>
        SendAsync(HttpMethod.Put, $"documents/{document.Id}", new { document.Title, document.MunicipalityIds, document.Roles, document.Text, document.Version }, IndexLimit, cancel);

    public Task<bool> DeleteAsync(int id, CancellationToken cancel = default) =>
        SendAsync(HttpMethod.Delete, $"documents/{id}", null, null, cancel);

    public Task<bool> ReplaceAllAsync(IReadOnlyList<AiDocumentPush> documents, CancellationToken cancel = default) =>
        SendAsync(HttpMethod.Post, "documents/sync", new { Documents = documents }, IndexLimit, cancel);

    public async Task<IReadOnlyList<AiDocumentInfo>?> ListAsync(CancellationToken cancel = default)
    {
        var settings = options.Value;
        if (!settings.Configured) return null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(ListLimit);
        try
        {
            using var message = Request(HttpMethod.Get, "documents", null);
            using var response = await http.SendAsync(message, timeout.Token);
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<List<AiDocumentInfo>>(HttpAiJson.Options, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or System.Text.Json.JsonException)
        {
            if (cancel.IsCancellationRequested) throw;
            logger.LogWarning("AI service is not available for the document list: {Reason}", ex.Message);
            return null;
        }
    }

    private async Task<bool> SendAsync(HttpMethod method, string path, object? body, TimeSpan? limit, CancellationToken cancel)
    {
        var settings = options.Value;
        if (!settings.Configured) return false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(limit ?? TimeSpan.FromSeconds(settings.TimeoutSeconds));
        try
        {
            using var message = Request(method, path, body);
            using var response = await http.SendAsync(message, timeout.Token);
            // Removing a document the service never had is fine: the goal ("it is not there") is already true.
            if (response.IsSuccessStatusCode || (method == HttpMethod.Delete && response.StatusCode == HttpStatusCode.NotFound)) return true;
            logger.LogWarning("AI service answered {Status} for {Method} {Path}.", (int)response.StatusCode, method, path);
            return false;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            if (cancel.IsCancellationRequested) throw;
            logger.LogWarning("AI service is not available for {Method} {Path}: {Reason}", method, path, ex.Message);
            return false;
        }
    }

    private HttpRequestMessage Request(HttpMethod method, string path, object? body)
    {
        var settings = options.Value;
        var message = new HttpRequestMessage(method, new Uri(new Uri(settings.BaseUrl.TrimEnd('/') + "/"), path));
        if (body is not null) message.Content = JsonContent.Create(body, options: HttpAiJson.Options);
        if (!string.IsNullOrWhiteSpace(settings.ApiKey)) message.Headers.Add("X-Api-Key", settings.ApiKey);
        return message;
    }
}
