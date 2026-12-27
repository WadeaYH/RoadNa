namespace RoadNa.Web.Data.Entities;

/// <summary>
/// The city manager ended a vote before its date, or cancelled it, and why. One per proposal.
/// Ended early: closes_at of the proposal moved to that moment, and the city decides as usual. Cancelled: the votes stay saved, but there is no result and no decision.
/// Mirrors the <c>proposal_end</c> table in DataBase/database-data.js.
/// </summary>
public class ProposalEnd
{
    public int ProposalId { get; set; }
    /// <summary>One of: early, cancelled (see Infrastructure/Statuses.Values.cs).</summary>
    public string Kind { get; set; } = "";
    /// <summary>Residents read it. They never see who wrote it.</summary>
    public string Reason { get; set; } = "";
    public int EndedById { get; set; }
    public DateTime EndedAt { get; set; } = DateTime.UtcNow;
    /// <summary>The closing date the question was published with.</summary>
    public DateTime FirstClosesAt { get; set; }

    public Proposal Proposal { get; set; } = null!;
    public AppUser EndedBy { get; set; } = null!;
}
