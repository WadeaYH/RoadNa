namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A document the staff AI chat reads: an uploaded file (its text is extracted when it is saved) or text the super admin typed.
/// Mirrors the <c>ai_document</c> table in DataBase/database-data.js. The web database is the source of truth;
/// the AI service only gets a copy of the active ones.
/// </summary>
public class AiDocument
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    /// <summary>The name the file had when it was uploaded (shown and used for the download). Null for typed text.</summary>
    public string? OriginalFileName { get; set; }
    /// <summary>The random name of the saved original on disk (no extension). Null for typed text.</summary>
    public string? StoredFileName { get; set; }
    public string? ContentType { get; set; }
    public long SizeBytes { get; set; }
    /// <summary>What the AI reads. For a file it is extracted when the file is saved.</summary>
    public string ExtractedText { get; set; } = "";
    /// <summary>active = the AI may read it, blocked = the AI never sees it (see Statuses.AiDocumentStatus).</summary>
    public string Status { get; set; } = Infrastructure.Statuses.AiDocumentStatus.Active;
    public int CreatedById { get; set; }
    public int UpdatedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public AppUser CreatedBy { get; set; } = null!;
    public AppUser UpdatedBy { get; set; } = null!;
    public List<AiDocumentRole> Roles { get; set; } = [];
    /// <summary>The cities whose staff may read it. None = shared by every city (also the cities added later).</summary>
    public List<AiDocumentCity> Cities { get; set; } = [];
}

/// <summary>One staff role that may read a document. Mirrors the <c>ai_document_role</c> table.</summary>
public class AiDocumentRole
{
    public int DocumentId { get; set; }
    public string Role { get; set; } = "";

    public AiDocument Document { get; set; } = null!;
}

/// <summary>One city whose staff may read a document. Mirrors the <c>ai_document_municipality</c> table. A document with no rows here is for every city.</summary>
public class AiDocumentCity
{
    public int DocumentId { get; set; }
    public int MunicipalityId { get; set; }

    public AiDocument Document { get; set; } = null!;
    public Municipality Municipality { get; set; } = null!;
}
