namespace RoadNa.Web.Services.Ai;

/// <summary>
/// The door to the AI service. Every method returns null when the service is off, slow or answers badly,
/// so callers always have a plan B and RoadNa keeps working without AI.
/// </summary>
public interface IAiClient
{
    Task<AiReportReply?> AnalyzeReportAsync(AiReportRequest request, CancellationToken cancel = default);
    /// <summary>The city's daily analysis, written by the model that runs on our own machine. Takes up to a few minutes: background only.</summary>
    Task<AiBriefingReply?> WriteBriefingAsync(AiBriefingRequest request, CancellationToken cancel = default);
    Task<AiTextReply?> ChatAsync(AiChatRequest request, CancellationToken cancel = default);
}
