namespace RoadNa.Web.Data.Entities;

/// <summary>
/// What the city decided after reading the results, and the message to voters. One per proposal.
/// Mirrors the <c>proposal_decision</c> table in DataBase/database-data.js.
/// </summary>
public class ProposalDecision
{
    public int ProposalId { get; set; }
    public int DecidedById { get; set; }
    /// <summary>One of: go_ahead, not_now, change_plan (see Infrastructure/Statuses.Values.cs).</summary>
    public string Choice { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime DecidedAt { get; set; } = DateTime.UtcNow;

    public Proposal Proposal { get; set; } = null!;
    public AppUser DecidedBy { get; set; } = null!;
}
