using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Auth;

/// <summary>The first screen each role sees after signing in (the same list the preview used in access.js).</summary>
public static class RoleHome
{
    public static string For(string? role) => role switch
    {
        Statuses.AppUserRole.Resident => "/resident/home",
        Statuses.AppUserRole.Reviewer => "/admin/review-assign",
        Statuses.AppUserRole.TeamMember => "/team/tasks?as=member",
        Statuses.AppUserRole.TeamLeader => "/team/tasks?as=leader",
        Statuses.AppUserRole.Supervisor => "/admin/check-work",
        Statuses.AppUserRole.Manager => "/admin/dashboard",
        Statuses.AppUserRole.Admin => "/admin/municipalities",
        _ => "/public/landing",
    };
}
