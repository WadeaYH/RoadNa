namespace RoadNa.Web.Data.Entities;

/// <summary>
/// One day's analysis of one city. Every AI card in the city reads its part of the same row, so two cards can never disagree.
/// Mirrors the <c>ai_briefing</c> table in DataBase/database-data.js.
/// </summary>
public class AiBriefing
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    /// <summary>The figures, the text and the suggestions as JSON (see Services/Briefings/BriefingContent).</summary>
    public string Content { get; set; } = "";
    /// <summary>False when the local model was off (or there was nothing to write about) and plain sentences were used: tried again soon.</summary>
    public bool ByModel { get; set; }
    public string? Model { get; set; }
    public DateTime GeneratedAt { get; set; }

    public Municipality Municipality { get; set; } = null!;
}
