using Microsoft.AspNetCore.Identity;

namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Every account: residents and staff. Each person has exactly one role. The super admin belongs to no city.
/// It is an ASP.NET Identity user (Id, Email, PasswordHash, PhoneNumber, lock-out and stamp columns come from
/// <see cref="IdentityUser{TKey}"/>) with the RoadNa columns added.
/// Mirrors the <c>app_user</c> table in DataBase/database-data.js.
/// </summary>
public class AppUser : IdentityUser<int>
{
    public int? MunicipalityId { get; set; }
    public string FullName { get; set; } = "";
    /// <summary>The district shown as "Home area" on the profile page.</summary>
    public int? HomeAreaId { get; set; }
    /// <summary>One of: resident, reviewer, team_member, team_leader, supervisor, manager, admin (see Infrastructure/Statuses.Values.cs).</summary>
    public string Role { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public bool VolunteerAvailable { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
    /// <summary>The day in Jordan a member of staff or a crew was last here, never the hour. Always null for a resident. Only the super admin sees it.</summary>
    public DateOnly? LastSeenOn { get; set; }
    /// <summary>How a resident's city was chosen: by location, by hand, or null when it is not known (accounts from before it was asked, and staff). Never a place.</summary>
    public string? CityFoundBy { get; set; }
    /// <summary>Set when somebody should look at this resident's name (Statuses.NameState). Only the super admin sees it, and nothing is ever turned off by it.</summary>
    public string? NameState { get; set; }
    public DateTime? NameStateAt { get; set; }
    /// <summary>The name of the person's photo files, or null. Only Services/Auth/PersonPhotoService opens them, after it checked who asks.</summary>
    public string? PhotoKey { get; set; }

    public Municipality? Municipality { get; set; }
    public Area? HomeArea { get; set; }
}
