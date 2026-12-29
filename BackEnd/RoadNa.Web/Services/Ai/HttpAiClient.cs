using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure.Options;

namespace RoadNa.Web.Services.Ai;

/// <summary>Talks to the Python AI service over HTTP (AI_SERVICE_BASE_URL). Failures are logged and turn into null.</summary>
public sealed class HttpAiClient(HttpClient http, IOptions<AiServiceOptions> options, ILogger<HttpAiClient> logger) : IAiClient
{
    // A new report is waiting for this answer, so it gets a short limit. The other calls wait as long as the settings say.
    private static readonly TimeSpan AnalyzeLimit = TimeSpan.FromSeconds(5);
    // Written in the background, by a local model that may first have to load into memory.
    private static readonly TimeSpan BriefingLimit = TimeSpan.FromMinutes(10);

    // Up to three pictures, by a model that may first have to load into memory.
    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(90);
    // Every photo alone (up to half a minute each) and then the comparison, in the background.
    private static readonly TimeSpan ReportCheckLimit = TimeSpan.FromMinutes(4);

    public Task<AiReportReply?> AnalyzeReportAsync(AiReportRequest request, CancellationToken cancel = default) =>
        PostAsync<AiReportRequest, AiReportReply>("analyze-report", request, AnalyzeLimit, cancel);

    public Task<AiBriefingReply?> WriteBriefingAsync(AiBriefingRequest request, CancellationToken cancel = default) =>
        PostAsync<AiBriefingRequest, AiBriefingReply>("briefing", request, BriefingLimit, cancel);

    public Task<AiForYouReply?> WriteForYouAsync(AiForYouRequest request, CancellationToken cancel = default) =>
        PostAsync<AiForYouRequest, AiForYouReply>("for-you", request, null, cancel);

    public Task<AiThingReply?> CheckThingAsync(AiThingRequest request, CancellationToken cancel = default) =>
        PostAsync<AiThingRequest, AiThingReply>("check-thing", request, CheckLimit, cancel);

    public Task<AiReportCheckReply?> CheckReportAsync(AiReportCheckRequest request, CancellationToken cancel = default) =>
        PostAsync<AiReportCheckRequest, AiReportCheckReply>("check-report", request, ReportCheckLimit, cancel);

    public Task<AiVehicleReply?> ReadVehicleAsync(AiVehicleRequest request, CancellationToken cancel = default) =>
        PostAsync<AiVehicleRequest, AiVehicleReply>("read-vehicle", request, CheckLimit, cancel);

    public Task<AiFitReply?> JudgeFitAsync(AiFitRequest request, CancellationToken cancel = default) =>
        PostAsync<AiFitRequest, AiFitReply>("fit-ad", request, CheckLimit, cancel);

    public Task<AiNameReply?> CheckNameAsync(AiNameRequest request, CancellationToken cancel = default) =>
        PostAsync<AiNameRequest, AiNameReply>("check-name", request, Auth.NameChecks.Limit, cancel);

    public Task<AiJobLineReply?> WriteJobLineAsync(AiJobLineRequest request, CancellationToken cancel = default) =>
        PostAsync<AiJobLineRequest, AiJobLineReply>("job-line", request, CheckLimit, cancel);

    public Task<AiChatReply?> ChatAsync(AiChatRequest request, CancellationToken cancel = default) =>
        PostAsync<AiChatRequest, AiChatReply>("chat", request, null, cancel);

    private async Task<TReply?> PostAsync<TRequest, TReply>(string path, TRequest body, TimeSpan? limit, CancellationToken cancel) where TReply : class
    {
        var settings = options.Value;
        if (!settings.Configured) return null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(limit ?? TimeSpan.FromSeconds(settings.TimeoutSeconds));
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, settings.Address(path))
            {
                Content = JsonContent.Create(body, options: HttpAiJson.Options)
            };
            if (!string.IsNullOrWhiteSpace(settings.ApiKey)) message.Headers.Add("X-Api-Key", settings.ApiKey);

            using var response = await http.SendAsync(message, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("AI service answered {Status} for {Path}.", (int)response.StatusCode, path);
                return null;
            }
            return await response.Content.ReadFromJsonAsync<TReply>(HttpAiJson.Options, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or System.Text.Json.JsonException)
        {
            if (cancel.IsCancellationRequested) throw;
            logger.LogWarning("AI service is not available for {Path}: {Reason}", path, ex.Message);
            return null;
        }
    }
}

internal static class HttpAiJson
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new(System.Text.Json.JsonSerializerDefaults.Web);
}
