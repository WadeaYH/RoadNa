namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A problem someone reported. The stage is its current state; report_event keeps every change with who and why.
/// Mirrors the <c>report</c> table in DataBase/database-data.js.
/// </summary>
public class Report
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public int MunicipalityId { get; set; }
    public int ReporterId { get; set; }
    public int CategoryId { get; set; }
    public int? AreaId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Address { get; set; }
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
    /// <summary>One of: low, medium, high, critical (see Infrastructure/Statuses.Values.cs).</summary>
    public string Priority { get; set; } = "";
    /// <summary>One of: review, waiting, assigned, in_progress, checking, closed, rejected, merged, withdrawn (see Infrastructure/Statuses.Values.cs).</summary>
    public string Stage { get; set; } = "";
    /// <summary>One of: resident, staff, proposal (see Infrastructure/Statuses.Values.cs).</summary>
    public string Source { get; set; } = "";
    /// <summary>One of: low, medium, high, critical (see Infrastructure/Statuses.Values.cs).</summary>
    public string? AiPriority { get; set; }
    public string? AiSummary { get; set; }
    public int? DuplicateOfId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Municipality Municipality { get; set; } = null!;
    public AppUser Reporter { get; set; } = null!;
    public Category Category { get; set; } = null!;
    public Area? Area { get; set; }
    public Report? DuplicateOf { get; set; }
}
