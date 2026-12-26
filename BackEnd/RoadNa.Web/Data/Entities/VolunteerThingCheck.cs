namespace RoadNa.Web.Data.Entities;

/// <summary>
/// One check of a thing by the AI on our own machine. Every question makes a new row; the newest one of an offer counts.
/// Mirrors the <c>volunteer_thing_check</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerThingCheck
{
    public int Id { get; set; }
    public int OfferId { get; set; }
    public DateTime AskedAt { get; set; }
    /// <summary>What the resident answered to the check before this one.</summary>
    public string? Explanation { get; set; }
    /// <summary>The unit the resident chose when the check before this one asked for it.</summary>
    public string? ChosenUnit { get; set; }
    /// <summary>How often the AI was asked without a usable answer.</summary>
    public short Tries { get; set; }
    public DateTime? NextTryAt { get; set; }

    public DateTime? FinishedAt { get; set; }
    /// <summary>One of: approved, fix, question, refused, stopped (see Infrastructure/Statuses.Values.cs). Null while it waits.</summary>
    public string? Result { get; set; }
    public string? Unit { get; set; }
    /// <summary>With a question: the second unit it can be.</summary>
    public string? OtherUnit { get; set; }
    /// <summary>What the pictures show, in the words of the AI. The manager reads it.</summary>
    public string? Shows { get; set; }
    public string? Model { get; set; }

    public VolunteerThing Thing { get; set; } = null!;
    public List<VolunteerThingProblem> Problems { get; set; } = [];
}

/// <summary>One thing that is wrong. The sentence for it is in Services/Volunteers/ThingChecks.cs. Mirrors <c>volunteer_thing_problem</c>.</summary>
public class VolunteerThingProblem
{
    public int CheckId { get; set; }
    public string Kind { get; set; } = "";

    public VolunteerThingCheck Check { get; set; } = null!;
}
