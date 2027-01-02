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
    /// <summary>The live list the model asks for instead of answering.</summary>
    public AiChatUse? Use { get; set; }
    /// <summary>What the model writes from the records; null for a service that is off by then.</summary>
    public Func<string, string>? Written { get; set; }
    public string? LastRecords { get; private set; }
    public AiBriefingReply? Briefing { get; set; }
    public AiBriefingRequest? LastBriefing { get; private set; }

    public AiThingReply? Thing { get; set; }
    public AiThingRequest? LastThing { get; private set; }
    /// <summary>Runs while a thing is being checked (its owner changes it, for example).</summary>
    public Func<CancellationToken, Task>? WhileChecking { get; set; }
    public async Task<AiThingReply?> CheckThingAsync(AiThingRequest request, CancellationToken cancel = default)
    {
        LastThing = request;
        if (WhileChecking is not null) await WhileChecking(cancel);
        cancel.ThrowIfCancellationRequested();
        return Thing;
    }

    public AiReportCheckReply? ReportCheck { get; set; }
    public AiReportCheckRequest? LastReportCheck { get; private set; }
    public async Task<AiReportCheckReply?> CheckReportAsync(AiReportCheckRequest request, CancellationToken cancel = default)
    {
        LastReportCheck = request;
        if (WhileChecking is not null) await WhileChecking(cancel);
        return ReportCheck;
    }

    /// <summary>The sentence for the crew: "" for a model that is not sure, null for a service that is off or older.</summary>
    public string? JobLine { get; set; }
    public List<AiJobLineRequest> JobLinesAsked { get; } = [];
    public async Task<AiJobLineReply?> WriteJobLineAsync(AiJobLineRequest request, CancellationToken cancel = default)
    {
        JobLinesAsked.Add(request);
        if (WhileChecking is not null) await WhileChecking(cancel);
        return JobLine is null ? null : new AiJobLineReply(JobLine);
    }

    public AiVehicleReply? Vehicle { get; set; }
    public AiVehicleRequest? LastVehicle { get; private set; }
    public Task<AiVehicleReply?> ReadVehicleAsync(AiVehicleRequest request, CancellationToken cancel = default)
    {
        LastVehicle = request;
        return Task.FromResult(Vehicle);
    }

    /// <summary>Answers about skills and things for an ad: a word for each text, or null for a service that is off.</summary>
    public Func<AiFitItem, string>? Fit { get; set; }
    /// <summary>The rules behind the model name: an AI service that was not started again has none.</summary>
    public string FitRules { get; set; } = RoadNa.Web.Services.Volunteers.FitWords.Rules;
    public List<AiFitRequest> FitAsked { get; } = [];
    public Task<AiFitReply?> JudgeFitAsync(AiFitRequest request, CancellationToken cancel = default)
    {
        FitAsked.Add(request);
        return Task.FromResult(Fit is null ? null : new AiFitReply(request.Items.ToDictionary(i => i.Key, Fit), "fake" + FitRules));
    }

    public AiForYouReply? ForYou { get; set; }
    public AiForYouRequest? LastForYou { get; private set; }
    public Task<AiForYouReply?> WriteForYouAsync(AiForYouRequest request, CancellationToken cancel = default)
    {
        LastForYou = request;
        return Task.FromResult(ForYou);
    }

    /// <summary>What the model says about a name: true for a name, false for something else, null for a service that is off.</summary>
    public Func<string, bool?>? IsName { get; set; }
    public List<string> NamesAsked { get; } = [];
    public Task<AiNameReply?> CheckNameAsync(AiNameRequest request, CancellationToken cancel = default)
    {
        NamesAsked.Add(request.Name);
        return Task.FromResult(IsName?.Invoke(request.Name) is { } yes ? new AiNameReply(yes) : null);
    }

    public Task<AiReportReply?> AnalyzeReportAsync(AiReportRequest request, CancellationToken cancel = default) => Task.FromResult(Report);
    public Task<AiBriefingReply?> WriteBriefingAsync(AiBriefingRequest request, CancellationToken cancel = default)
    {
        LastBriefing = request;
        return Task.FromResult(Briefing);
    }
    /// <summary>An AI service that was started before the live lists existed.</summary>
    public bool OldService { get; set; }
    public async Task<AiChatReply?> ChatAsync(AiChatRequest request, CancellationToken cancel = default)
    {
        LastChat = request;
        if (WhileChatting is not null) await WhileChatting(cancel);
        cancel.ThrowIfCancellationRequested();
        if (request.Records is null) return (Use is null ? Chat : new AiChatReply("", [], Use)) is { } reply ? reply with { LooksAtLists = !OldService } : null;
        LastRecords = request.Records;
        return Written is null ? null : new AiChatReply(Written(request.Records), []);
    }
}
