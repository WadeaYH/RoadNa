namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A code sent to an email address before an account exists. Only the newest row of an email counts, so a new code ends the old one.
/// The code itself is never here: only a keyed hash, whose key stands in .env (SIGN_UP_CODE_KEY). Rows are removed after a day (StaffNoticeWorker).
/// Mirrors the <c>sign_up_code</c> table in DataBase/database-data.js.
/// </summary>
public class SignUpCode
{
    public int Id { get; set; }
    /// <summary>In capital letters, as Identity compares emails.</summary>
    public string Email { get; set; } = "";
    public string CodeHash { get; set; } = "";
    /// <summary>The browser that asked, as a hash of the random word in its cookie. The code and the confirmation work only there.</summary>
    public string BrowserHash { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public byte Tries { get; set; }
    /// <summary>When the right code was written.</summary>
    public DateTime? ConfirmedAt { get; set; }
    /// <summary>When an account was made with it. It works only once.</summary>
    public DateTime? UsedAt { get; set; }
}
