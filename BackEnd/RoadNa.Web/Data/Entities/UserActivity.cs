namespace RoadNa.Web.Data.Entities;

/// <summary>
/// How often one person opened a page, or asked the AI about a subject, in one week. Never their words. Kept 8 weeks.
/// Only for that person's own "For you" cards. Mirrors the <c>user_activity</c> table in DataBase/database-data.js.
/// </summary>
public class UserActivity
{
    public int UserId { get; set; }
    public int MunicipalityId { get; set; }
    /// <summary>The role they had. Another role starts again from nothing.</summary>
    public string Role { get; set; } = "";
    public DateOnly WeekStart { get; set; }
    /// <summary>page or subject (see Statuses.UserActivityKind).</summary>
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public int Times { get; set; }

    public AppUser User { get; set; } = null!;
    public Municipality Municipality { get; set; } = null!;
}

/// <summary>
/// One "For you" card of one person: what they decided about it, and its place this week.
/// Mirrors the <c>for_you_card</c> table in DataBase/database-data.js.
/// </summary>
public class ForYouCard
{
    public int UserId { get; set; }
    public int MunicipalityId { get; set; }
    public string Card { get; set; } = "";
    /// <summary>always, never, or null: RoadNa decides (see Statuses.ForYouCardChoice).</summary>
    public string? Choice { get; set; }
    /// <summary>1 to 3 this week, or null when it is not shown.</summary>
    public byte? Place { get; set; }
    public string? Reason { get; set; }
    public string? Sentence { get; set; }
    public DateTime? ChosenAt { get; set; }

    public AppUser User { get; set; } = null!;
    public Municipality Municipality { get; set; } = null!;
}
