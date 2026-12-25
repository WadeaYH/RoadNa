using RoadNa.Web.Services.Ai;

namespace RoadNa.Tests.Services;

/// <summary>A pretend AI service. Leave a reply null to act like a service that is switched off.</summary>
public sealed class FakeAiClient : IAiClient
{
    public AiReportReply? Report { get; set; }
    public AiChatReply? Chat { get; set; }
    /// <summary>Runs while the answer is being written (a person pressing Stop, for example).</summary>
    public Func<CancellationToken, Task>? WhileChatting { get; set; }
    public AiChatRequest? LastChat { get; private set; }
    public AiBriefingReply? Briefing { get; set; }
    public AiBriefingRequest? LastBriefing { get; private set; }

    public AiForYouReply? ForYou { get; set; }
    public AiForYouRequest? LastForYou { get; private set; }
    public Task<AiForYouReply?> WriteForYouAsync(AiForYouRequest request, CancellationToken cancel = default)
    {
        LastForYou = request;
        return Task.FromResult(ForYou);
    }

    public Task<AiReportReply?> AnalyzeReportAsync(AiReportRequest request, CancellationToken cancel = default) => Task.FromResult(Report);
    public Task<AiBriefingReply?> WriteBriefingAsync(AiBriefingRequest request, CancellationToken cancel = default)
    {
        LastBriefing = request;
        return Task.FromResult(Briefing);
    }
    public async Task<AiChatReply?> ChatAsync(AiChatRequest request, CancellationToken cancel = default)
    {
        LastChat = request;
        if (WhileChatting is not null) await WhileChatting(cancel);
        cancel.ThrowIfCancellationRequested();
        return Chat;
    }
}
