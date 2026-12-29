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
    /// <summary>One short sentence, without numbers, for each "For you" card. Background only.</summary>
    Task<AiForYouReply?> WriteForYouAsync(AiForYouRequest request, CancellationToken cancel = default);
    /// <summary>Does a thing a resident lends or gives fit its pictures and the rules? Always the model on our own machine. Background only.</summary>
    Task<AiThingReply?> CheckThingAsync(AiThingRequest request, CancellationToken cancel = default);
    /// <summary>What do the photos of a report show, and do they fit its words? The model on our own machine; NVIDIA only when the owner turned that on in the AI service. Background only.</summary>
    Task<AiReportCheckReply?> CheckReportAsync(AiReportCheckRequest request, CancellationToken cancel = default);
    /// <summary>What kind of vehicle is it, and what stands on its plate? Always the model on our own machine. A manager waits for it, but can go on without it.</summary>
    Task<AiVehicleReply?> ReadVehicleAsync(AiVehicleRequest request, CancellationToken cancel = default);
    /// <summary>Do these skills and things help with an ad? Always the model on our own machine. Background only.</summary>
    Task<AiFitReply?> JudgeFitAsync(AiFitRequest request, CancellationToken cancel = default);
    /// <summary>Could this text be a person's name? Always the model on our own machine, and at most 4 seconds.</summary>
    Task<AiNameReply?> CheckNameAsync(AiNameRequest request, CancellationToken cancel = default);
    /// <summary>One sentence that says what is there at a job, for its crew. Always the model on our own machine. Background only.</summary>
    Task<AiJobLineReply?> WriteJobLineAsync(AiJobLineRequest request, CancellationToken cancel = default);
    /// <summary>Null when the service is off. Throws <see cref="OperationCanceledException"/> when the person stopped it (<paramref name="cancel"/>).</summary>
    Task<AiChatReply?> ChatAsync(AiChatRequest request, CancellationToken cancel = default);
}
