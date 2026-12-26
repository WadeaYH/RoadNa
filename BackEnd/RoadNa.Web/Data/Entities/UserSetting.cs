namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A person's profile choices: what the public may see and which messages they want. One row per account.
/// Mirrors the <c>user_setting</c> table in DataBase/database-data.js.
/// </summary>
public class UserSetting
{
    public int UserId { get; set; }
    public bool ShowFirstName { get; set; } = true;
    public bool AllowContact { get; set; } = true;
    public bool NotifyEmail { get; set; } = true;
    public bool NotifyPush { get; set; } = true;
    public bool NotifySmsCritical { get; set; }
    public bool NotifyWeeklyDigest { get; set; }
    /// <summary>"Keep things ready for me": off means nothing this person opens or asks is counted.</summary>
    public bool ForYou { get; set; } = true;

    // Email for a staff message: null is off, otherwise the moment it was turned on. Older messages are never emailed.
    public DateTime? EmailJobLateSince { get; set; }
    public DateTime? EmailDecisionSince { get; set; }
    public DateTime? EmailSentBackSince { get; set; }

    public AppUser User { get; set; } = null!;
}
