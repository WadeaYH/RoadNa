namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A neighbour's upvote. The key allows one vote per account per report.
/// Mirrors the <c>report_vote</c> table in DataBase/database-data.js.
/// </summary>
public class ReportVote
{
    public int ReportId { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Report Report { get; set; } = null!;
    public AppUser User { get; set; } = null!;
}
