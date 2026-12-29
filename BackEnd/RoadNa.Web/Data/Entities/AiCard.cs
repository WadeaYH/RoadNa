namespace RoadNa.Web.Data.Entities;

/// <summary>
/// One card RoadNa AI wrote to help a person decide. Every question makes a new row; the newest one counts. It never changes a report by itself.
/// Mirrors the <c>ai_card</c> table in DataBase/database-data.js.
/// </summary>
public class AiCard
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    /// <summary>One of <c>Statuses.AiCardKind</c>: a new report for the reviewer, a repair for the supervisor, the jobs of a crew.</summary>
    public string Kind { get; set; } = "";
    public int? ReportId { get; set; }
    public int? TeamId { get; set; }
    /// <summary>The photos it looked at, as in <c>ReportPhotos.Seen</c>: "12-15".</summary>
    public string? PhotoIds { get; set; }

    public DateTime AskedAt { get; set; }
    /// <summary>How often the AI was asked without a usable answer.</summary>
    public short Tries { get; set; }
    public DateTime? NextTryAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    /// <summary>One of <c>Statuses.AiCardResult</c>. Null while it waits.</summary>
    public string? Result { get; set; }

    /// <summary>What the photos show, in the words of the AI.</summary>
    public string? Shows { get; set; }
    public string? PhotoMatch { get; set; }
    public string? WordsClear { get; set; }
    public string? PhotoQuality { get; set; }
    public string? Danger { get; set; }
    public int? CategoryId { get; set; }
    public string? Priority { get; set; }
    /// <summary>One of <c>Statuses.AiCardAdvice</c>.</summary>
    public string? Advice { get; set; }
    /// <summary>How the words and the photos compare, in the words of the AI.</summary>
    public string? Explanation { get; set; }
    /// <summary>0 to 100, worked out from the facts above by the AI service, never by the model.</summary>
    public byte? Confidence { get; set; }
    public string? Model { get; set; }
    /// <summary>True when a model on the internet answered (the switch AI_SERVICE_PHOTO_FALLBACK, off by default).</summary>
    public bool Outside { get; set; }

    public Municipality Municipality { get; set; } = null!;
    public Report? Report { get; set; }
    public Team? Team { get; set; }
    public Category? Category { get; set; }
}
