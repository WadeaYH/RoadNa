using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Auth;

/// <summary>The first screen each role sees after signing in (the same list the preview used in access.js).</summary>
public static class RoleHome
{
    public static string For(string? role) => role switch
    {
        Statuses.AppUserRole.Resident => "/resident/home",
        Statuses.AppUserRole.Reviewer => "/admin/review-assign",
        Statuses.AppUserRole.TeamMember => "/team/today",
        Statuses.AppUserRole.TeamLeader => "/team/today",
        Statuses.AppUserRole.Supervisor => "/admin/check-work",
        Statuses.AppUserRole.Manager => "/admin/dashboard",
        Statuses.AppUserRole.Admin => "/admin/municipalities",
        _ => "/public/landing",
    };

    /// <summary>Where "Back" goes on the face or fingerprint page: to the profile it was opened from. The super admin has no profile page.</summary>
    public static (string Href, string Text) BackFromSecurity(string? role) => role switch
    {
        Statuses.AppUserRole.Resident => ("/resident/profile", "Back to my profile"),
        Statuses.AppUserRole.TeamMember or Statuses.AppUserRole.TeamLeader => ("/team/profile", "Back to my profile"),
        Statuses.AppUserRole.Admin => (For(role), "Back to cities"),
        _ => ("/admin/profile", "Back to my profile"),
    };
}
