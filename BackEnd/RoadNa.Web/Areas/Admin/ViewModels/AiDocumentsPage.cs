using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.AiDocuments;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The super admin's AI documents screen.</summary>
public sealed record AiDocumentsPage(AiDocumentBoard Board)
{
    public static readonly string[] Roles = Statuses.AiDocumentRoleRole.All;

    public static string RoleLabel(string role) => role switch
    {
        Statuses.AppUserRole.Reviewer => "Reviewer", Statuses.AppUserRole.TeamMember => "Team member", Statuses.AppUserRole.TeamLeader => "Team leader",
        Statuses.AppUserRole.Supervisor => "Supervisor", Statuses.AppUserRole.Manager => "Manager", Statuses.AppUserRole.Admin => "Super admin", _ => role,
    };

    /// <summary>"All staff roles" when every role is chosen, else the names.</summary>
    public static string RolesText(IReadOnlyList<string> roles) =>
        roles.Count == Roles.Length ? "All staff roles" : string.Join(", ", roles.Select(RoleLabel));

    public static string SizeText(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / 1024.0 / 1024.0:0.#} MB",
    };

    /// <summary>Time in Jordan, the way the other screens show it.</summary>
    public static string When(DateTime utc) => AmmanTime.ToLocal(utc).ToString("d MMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}
