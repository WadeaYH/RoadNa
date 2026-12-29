using System.Text.Json.Serialization;

namespace RoadNa.Web.Services.Ai;

// What is sent to the AI service and what comes back. Plain records, serialised as camelCase JSON.
// The AI service never gets a database connection: everything it may use is in the request.

public sealed record AiCategory(int Id, string Name, string Keywords);

/// <summary>Card on the review screen: suggest a category and a priority for a new report.</summary>
public sealed record AiReportRequest(string Title, string Description, IReadOnlyCollection<string> Flags, IReadOnlyList<AiCategory> Categories);

public sealed record AiReportReply(int? CategoryId, string? Priority, string? Summary);

// The daily analysis: facts per subject go in, one text per subject and the most important steps come out.
public sealed record AiBriefingFact(string Id, string Level, string Text, string? Next);
public sealed record AiBriefingSection(string Key, List<AiBriefingFact> Facts);
public sealed record AiBriefingRequest(string City, string Date, List<AiBriefingSection> Sections);
public sealed record AiBriefingText(string Headline, string Analysis);
public sealed record AiBriefingStep(string Title, string Why, string Urgency, List<string> Facts);
/// <summary><see cref="ByModel"/> is false when the model was off and the AI service used plain sentences.</summary>
public sealed record AiBriefingReply(bool ByModel, string Model, Dictionary<string, AiBriefingText> Sections, List<AiBriefingStep> Actions);

/// <summary>Staff chat (RAG). The city and role come from the signed-in account on the server, never from the browser.</summary>
/// <param name="History">The earlier questions of this chat with their answers, oldest first.</param>
/// <param name="Lists">The live lists this person may ask about. The model can only choose one of them; the website reads it.</param>
/// <param name="Records">The list the website read, for the second half of a live answer: the model writes from it and nothing else.</param>
/// <param name="Card">The rows of <paramref name="Records"/> stand in a card under the answer, so the model does not write them again.</param>
public sealed record AiChatRequest(int MunicipalityId, string Role, string Question, IReadOnlyList<AiChatTurn> History,
    IReadOnlyList<AiChatList>? Lists = null, string? Records = null, bool Card = false)
{
    public IReadOnlyList<AiChatList> Lists { get; init; } = Lists ?? [];
}

public sealed record AiChatList(string Key, string Name, string About);

public sealed record AiChatTurn(string Question, string Answer);

/// <summary>The answer, and the parts of the documents it used. With <paramref name="Use"/> there is no answer yet: the model asks for that list first.</summary>
/// <param name="LooksAtLists">False from an AI service that was started before the live lists existed: it ignores them without a word.</param>
public sealed record AiChatReply(string Text, List<AiChatPart>? Sources, AiChatUse? Use = null, bool LooksAtLists = false);

/// <param name="Report">The number of a report, only for the list about one report.</param>
/// <param name="Question">The question in full, also when it was a follow-up.</param>
public sealed record AiChatUse(string List, string? Report, string? Question);

/// <param name="Number">The [n] in the answer.</param>
/// <param name="DocumentId">A document of the super admin, or null for a file of the AI service (<paramref name="FileName"/>).</param>
public sealed record AiChatPart(int Number, string Title, string Section, string Passage, int? DocumentId, string? FileName)
{
    /// <summary>The card of a live answer. The website makes it; whatever the AI service sends under this name is never read.</summary>
    [JsonIgnore] public string? Card { get; init; }
}

// ---------- /for-you (one sentence for each card of one person; it gets no name and no numbers) ----------
public sealed record AiForYouCard(string Key, string Title, string About);
public sealed record AiForYouRequest(string Role, IReadOnlyList<AiForYouCard> Cards);
public sealed record AiForYouReply(Dictionary<string, string> Sentences);

// ---------- /check-thing (a thing a resident lends or gives; it gets no name, phone number, email or address of a person) ----------
/// <param name="Pictures">The pictures as files; JSON carries them as base64.</param>
public sealed record AiThingRequest(string Name, string Type, int Quantity, bool Give, string? Condition, string? Note, string? Explanation, string? Unit, IReadOnlyList<byte[]> Pictures);
/// <summary>Not trusted as it is: ThingChecks.Read says whether it can be used.</summary>
public sealed record AiThingReply(string? Result, List<string>? Problems, string? Unit, string? OtherUnit, string? Shows, string? Model);

// ---------- /check-report (the photos and the words of a new report; it gets no name, phone number, address or place on the map) ----------
/// <param name="CategoryId">The kind of work on the report now.</param>
/// <param name="Pictures">The photos as files; JSON carries them as base64.</param>
public sealed record AiReportCheckRequest(string Title, string Description, IReadOnlyCollection<string> Flags, int CategoryId, IReadOnlyList<AiCategory> Categories, IReadOnlyList<byte[]> Pictures);
/// <summary>Not trusted as it is: ReportCards.Read says whether it can be used.</summary>
public sealed record AiReportCheckReply(string? Shows, string? Match, string? Words, string? Quality, string? Danger, int? CategoryId, string? Priority, string? Advice, string? Explanation, int? Confidence, string? Model, bool Outside);

// ---------- /read-vehicle (photos of the city's own vehicle) ----------
/// <summary>A photo of the vehicle, one of its plate, or both. JSON carries them as base64.</summary>
public sealed record AiVehicleRequest(byte[]? Vehicle, byte[]? Plate);
/// <summary>Not trusted as it is: VehicleLookService reads it.</summary>
public sealed record AiVehicleReply(string? Vehicle, string? Kind, string? Plate, string? Model);

// ---------- /fit-ad (do these skills and things help with an ad? Neutral labels: no name, no place, no days) ----------
/// <param name="Type">"person" for what somebody can do, or "thing".</param>
public sealed record AiFitItem(string Key, string Type, string Words);
public sealed record AiFitRequest(string Kind, string Title, string? Details, IReadOnlyList<AiFitItem> Items);
/// <summary>Not trusted as it is: FitWords.Read says whether it can be used.</summary>
public sealed record AiFitReply(Dictionary<string, string>? Fits, string? Model);

// ---------- /check-name (could this text be a person's name? The one question that holds a name, so the AI service only ever asks the model on this computer) ----------
public sealed record AiNameRequest(string Name);
public sealed record AiNameReply(bool IsName);

// ---------- /job-line (what is there at a job, one sentence for its crew; no address, no crew and no place on the map) ----------
/// <param name="Kind">The name of the kind of problem.</param>
/// <param name="Shows">What the AI already saw in the photos.</param>
public sealed record AiJobLineRequest(string Title, string Description, string Kind, string Shows);
/// <param name="Line">Empty: nothing that can be used.</param>
public sealed record AiJobLineReply(string? Line);
