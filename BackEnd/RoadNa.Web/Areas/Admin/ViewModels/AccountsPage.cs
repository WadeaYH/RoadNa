using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The super admin's accounts screen: staff, teams and departments of every city.</summary>
public sealed record AccountsPage(AccountsBoard Board)
{
    public static string RoleLabel(string role) => role switch
    {
        Statuses.AppUserRole.Reviewer => "Reviewer", Statuses.AppUserRole.TeamMember => "Team member", Statuses.AppUserRole.TeamLeader => "Team leader",
        Statuses.AppUserRole.Supervisor => "Supervisor", Statuses.AppUserRole.Manager => "Manager", Statuses.AppUserRole.Admin => "Super admin", _ => role,
    };

    public static readonly string[] StaffRoles =
        [Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.Manager];
}
