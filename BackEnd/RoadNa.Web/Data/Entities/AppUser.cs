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

    public Municipality? Municipality { get; set; }
    public Area? HomeArea { get; set; }
}
