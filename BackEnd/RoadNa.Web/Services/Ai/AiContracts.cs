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
public sealed record AiChatRequest(int MunicipalityId, string Role, string Question, IReadOnlyList<AiChatTurn> History);

public sealed record AiChatTurn(string Question, string Answer);

/// <summary>The answer, and the parts of the documents it used.</summary>
public sealed record AiChatReply(string Text, List<AiChatPart>? Sources);

/// <param name="Number">The [n] in the answer.</param>
/// <param name="DocumentId">A document of the super admin, or null for a file of the AI service (<paramref name="FileName"/>).</param>
public sealed record AiChatPart(int Number, string Title, string Section, string Passage, int? DocumentId, string? FileName);

// ---------- /for-you (one sentence for each card of one person; it gets no name and no numbers) ----------
public sealed record AiForYouCard(string Key, string Title, string About);
public sealed record AiForYouRequest(string Role, IReadOnlyList<AiForYouCard> Cards);
public sealed record AiForYouReply(Dictionary<string, string> Sentences);
