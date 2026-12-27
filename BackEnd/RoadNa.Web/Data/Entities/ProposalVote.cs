namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A resident's vote. The key allows one vote per account; changing it updates the row.
/// Mirrors the <c>proposal_vote</c> table in DataBase/database-data.js.
/// </summary>
public class ProposalVote
{
    public int ProposalId { get; set; }
    public int UserId { get; set; }
    public int OptionId { get; set; }
    public DateTime VotedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ChangedAt { get; set; }
    /// <summary>How the voter's city was chosen when they voted (Statuses.CityFoundBy), or null when it was not known.</summary>
    public string? CityFoundBy { get; set; }

    public Proposal Proposal { get; set; } = null!;
    public AppUser User { get; set; } = null!;
    public ProposalOption Option { get; set; } = null!;
}
