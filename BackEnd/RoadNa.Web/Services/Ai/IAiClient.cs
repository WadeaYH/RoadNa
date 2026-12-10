namespace RoadNa.Web.Services.Ai;

/// <summary>
/// The door to the AI service. Every method returns null when the service is off, slow or answers badly,
/// so callers always have a plan B and RoadNa keeps working without AI.
/// </summary>
public interface IAiClient
{
    Task<AiReportReply?> AnalyzeReportAsync(AiReportRequest request, CancellationToken cancel = default);
    Task<AiTextReply?> SummarizeAsync(AiFiguresRequest request, CancellationToken cancel = default);
    Task<AiTextReply?> ChatAsync(AiChatRequest request, CancellationToken cancel = default);
}
