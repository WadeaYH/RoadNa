namespace RoadNa.Web.Data.Entities;

/// <summary>
/// What the manager decided about an escalation, and the message the supervisor sees. One per escalation.
/// Mirrors the <c>escalation_decision</c> table in DataBase/database-data.js.
/// </summary>
public class EscalationDecision
{
    public int EscalationId { get; set; }
    public int DecidedById { get; set; }
    /// <summary>One of: move_crew, call_help, overtime, extend, send_crew (see Infrastructure/Statuses.Values.cs).</summary>
    public string Choice { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime DecidedAt { get; set; } = DateTime.UtcNow;

    public Escalation Escalation { get; set; } = null!;
    public AppUser DecidedBy { get; set; } = null!;
}
