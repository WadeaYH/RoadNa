namespace RoadNa.Web.Services.Ai;

// What is sent to the AI service and what comes back. Plain records, serialised as camelCase JSON.
// The AI service never gets a database connection: everything it may use is in the request.

public sealed record AiCategory(int Id, string Name, string Keywords);

/// <summary>Card on the review screen: suggest a category and a priority for a new report.</summary>
public sealed record AiReportRequest(string Title, string Description, IReadOnlyCollection<string> Flags, IReadOnlyList<AiCategory> Categories);

public sealed record AiReportReply(int? CategoryId, string? Priority, string? Summary);

/// <summary>Summary cards on the dashboard overview and the finance analysis: the numbers go in, a few plain sentences come out.</summary>
public sealed record AiFiguresRequest(int MunicipalityId, string Topic, object Figures);

/// <summary>Staff chat (RAG). The city and role come from the signed-in account on the server, never from the browser.</summary>
public sealed record AiChatRequest(int MunicipalityId, string Role, string Question);

public sealed record AiTextReply(string Text);
