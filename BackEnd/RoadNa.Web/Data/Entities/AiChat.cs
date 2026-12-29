namespace RoadNa.Web.Data.Entities;

/// <summary>
/// One conversation of one staff member with RoadNa AI, in one city. Only the person who made it ever sees it.
/// Mirrors the <c>ai_chat</c> table in DataBase/database-data.js.
/// </summary>
public class AiChat
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int MunicipalityId { get; set; }
    /// <summary>The first question, until the person gives it another name.</summary>
    public string Title { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime LastMessageAt { get; set; }
    /// <summary>Set for the short time in which Undo works; then the row is really deleted (see Services/Ai/ChatWorker).</summary>
    public DateTime? DeletedAt { get; set; }

    public AppUser User { get; set; } = null!;
    public Municipality Municipality { get; set; } = null!;
    public List<AiChatMessage> Messages { get; set; } = [];
}

/// <summary>One question and its answer. The question is saved before the AI starts. Mirrors the <c>ai_chat_message</c> table.</summary>
public class AiChatMessage
{
    public int Id { get; set; }
    public int ChatId { get; set; }
    public string Question { get; set; } = "";
    public string? Answer { get; set; }
    /// <summary>See Statuses.AiChatMessageState.</summary>
    public string State { get; set; } = Infrastructure.Statuses.AiChatMessageState.Writing;
    /// <summary>The role of the person when they asked: it decides which documents were read.</summary>
    public string Role { get; set; } = "";
    public DateTime AskedAt { get; set; }
    public DateTime? AnsweredAt { get; set; }

    public AiChat Chat { get; set; } = null!;
    public List<AiChatSource> Sources { get; set; } = [];
}

/// <summary>One part of a document an answer used, as it was on that day. Mirrors the <c>ai_chat_source</c> table.</summary>
public class AiChatSource
{
    public int MessageId { get; set; }
    /// <summary>The number in the answer: [2] is source 2.</summary>
    public byte Number { get; set; }
    public string Title { get; set; } = "";
    /// <summary>The heading above the part, or null.</summary>
    public string? Section { get; set; }
    public string Passage { get; set; } = "";
    /// <summary>A document the super admin manages. Null when it was removed later, or for a file of the AI service (<see cref="FileName"/>).</summary>
    public int? DocumentId { get; set; }
    public string? FileName { get; set; }
    /// <summary>The card of a live answer as JSON (Services/LiveRecords/LiveCard), so an old chat looks the same later. Null for documents and for answers from before the cards.</summary>
    public string? Card { get; set; }

    public AiChatMessage Message { get; set; } = null!;
    public AiDocument? Document { get; set; }
}
