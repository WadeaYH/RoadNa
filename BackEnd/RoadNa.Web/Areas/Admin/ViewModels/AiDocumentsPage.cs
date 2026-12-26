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

    /// <summary>"12 saved questions used it": saved, because the questions of a deleted chat are not in the number.</summary>
    public static string QuestionsText(int questions) => questions switch
    {
        0 => "No saved question used it yet",
        1 => "1 saved question used it",
        _ => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{questions:N0} saved questions used it"),
    };

    public static string SizeText(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / 1024.0 / 1024.0:0.#} MB",
    };

    /// <summary>What kind of file it is, in words staff know: "PDF", "Word", "Excel".</summary>
    public static string KindText(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".pdf" => "PDF", ".docx" => "Word", ".xlsx" => "Excel", ".pptx" => "PowerPoint", ".html" or ".htm" => "Web page", ".csv" => "Table (CSV)", ".json" => "JSON", _ => "Text file",
    };

    /// <summary>The day in Jordan, the way the other screens show it.</summary>
    public static string Day(DateTime utc) => AmmanTime.ToLocal(utc).ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
}
