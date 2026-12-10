namespace RoadNa.Web.Data.Entities;

/// <summary>
/// One answer residents can pick. Two to four per proposal.
/// Mirrors the <c>proposal_option</c> table in DataBase/database-data.js.
/// </summary>
public class ProposalOption
{
    public int Id { get; set; }
    public int ProposalId { get; set; }
    public string Label { get; set; } = "";
    public byte SortOrder { get; set; }

    public Proposal Proposal { get; set; } = null!;
}
