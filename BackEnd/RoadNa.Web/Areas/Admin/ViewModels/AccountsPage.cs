using System.Reflection;
using RoadNa.Web.Areas.Admin.Controllers;
using RoadNa.Web.Areas.Team.Controllers;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>One staff screen and the roles that may open it.</summary>
public sealed record ScreenAccess(string Name, string Href, IReadOnlySet<string> Roles);

/// <summary>The super admin's accounts screen: staff, teams and departments of every city. EmailOn: real emails are sent.</summary>
public sealed record AccountsPage(AccountsBoard Board, bool EmailOn, IReadOnlyList<NameToLookAt> Names)
{
    public static string RoleLabel(string role) => role switch
    {
        Statuses.AppUserRole.Reviewer => "Reviewer", Statuses.AppUserRole.TeamMember => "Team member", Statuses.AppUserRole.TeamLeader => "Team leader",
        Statuses.AppUserRole.Supervisor => "Supervisor", Statuses.AppUserRole.Manager => "Manager", Statuses.AppUserRole.Admin => "Super admin", _ => role,
    };

    public static readonly string[] StaffRoles =
        [Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.Manager];

    /// <summary>The columns of "What each role can open".</summary>
    public static readonly string[] AccessRoles =
        [Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager, Statuses.AppUserRole.Admin];

    /// <summary>What each role can open, read from the same [AllowRoles] rule that guards the screen, so the table is always true.</summary>
    public static IReadOnlyList<ScreenAccess> Screens { get; } =
    [
        Screen<DashboardController>("Dashboard", "/admin/dashboard"),
        Screen<DayEndController>("How the day ended", "/admin/day-end"),
        Screen<WorkBoardController>("Work board", "/admin/work-board"),
        Screen<ReviewAssignController>("Review and assign", "/admin/review-assign"),
        Screen<CheckWorkController>("Check work", "/admin/check-work"),
        Screen<SlaOrdersController>("Deadlines", "/admin/sla-orders"),
        Screen<ArchiveController>("Archive", "/admin/archive"),
        Screen<CrewsController>("Crews", "/admin/crews"),
        Screen<PeopleController>("People", "/admin/people"),
        Screen<VehiclesController>("Vehicles", "/admin/vehicles"),
        Screen<ShiftsController>("Shifts", "/admin/shifts"),
        Screen<TasksController>("Team tasks", "/team/tasks"),
        Screen<OpsMapController>("Operations map", "/admin/ops-map"),
        Screen<LiveMapController>("Live map and City view", "/admin/live-map"),
        Screen<HeatmapController>("Heat map", "/admin/heatmap"),
        Screen<CommunityController>("Community votes", "/admin/community"),
        Screen<VolunteersController>("Volunteer work", "/admin/volunteers"),
        Screen<FinanceController>("Budget and costs", "/admin/finance"),
        Screen<MunicipalitiesController>("Cities", "/admin/municipalities"),
        Screen<AccountsController>("Accounts and teams", "/admin/accounts"),
        Screen<AiDocumentsController>("AI documents", "/admin/ai-documents"),
    ];

    private static ScreenAccess Screen<TController>(string name, string href) =>
        new(name, href, typeof(TController).GetCustomAttribute<AllowRolesAttribute>()!.Roles!.Split(',').ToHashSet());
}
