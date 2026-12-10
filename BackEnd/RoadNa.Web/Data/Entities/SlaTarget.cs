namespace RoadNa.Web.Data.Entities;

/// <summary>
/// How fast a city promises to respond and fix, per priority. The due date of a new work order comes from here.
/// Mirrors the <c>sla_target</c> table in DataBase/database-data.js.
/// </summary>
public class SlaTarget
{
    public int MunicipalityId { get; set; }
    /// <summary>One of: low, medium, high, critical (see Infrastructure/Statuses.Values.cs).</summary>
    public string Priority { get; set; } = "";
    public short RespondHours { get; set; }
    public short FixHours { get; set; }

    public Municipality Municipality { get; set; } = null!;
}
