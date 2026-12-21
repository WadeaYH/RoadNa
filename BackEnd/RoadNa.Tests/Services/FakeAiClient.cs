using RoadNa.Web.Services.Ai;

namespace RoadNa.Tests.Services;

/// <summary>A pretend AI service. Leave a reply null to act like a service that is switched off.</summary>
public sealed class FakeAiClient : IAiClient
{
    public AiReportReply? Report { get; set; }
    public AiTextReply? Text { get; set; }
    public AiChatRequest? LastChat { get; private set; }
    public AiBriefingReply? Briefing { get; set; }
    public AiBriefingRequest? LastBriefing { get; private set; }

    public Task<AiReportReply?> AnalyzeReportAsync(AiReportRequest request, CancellationToken cancel = default) => Task.FromResult(Report);
    public Task<AiBriefingReply?> WriteBriefingAsync(AiBriefingRequest request, CancellationToken cancel = default)
    {
        LastBriefing = request;
        return Task.FromResult(Briefing);
    }
    public Task<AiTextReply?> ChatAsync(AiChatRequest request, CancellationToken cancel = default)
    {
        LastChat = request;
        return Task.FromResult(Text);
    }
}
