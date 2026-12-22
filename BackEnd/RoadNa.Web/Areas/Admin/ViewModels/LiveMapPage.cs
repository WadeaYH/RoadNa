using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>
/// The live map and City mode read the same real data: crews with their open jobs, report pins and escalations.
/// <see cref="CanAssign"/> is true for the reviewer, who gives reports to crews. The manager decides escalations and
/// only watches the crews; the super admin looks.
/// </summary>
public sealed record LiveMapPage(LiveMapData Map, string Role, string ViewerName, bool CanAssign)
{
    public string ClassicHome => CanAssign ? "/admin/review-assign" : "/admin/dashboard";

    /// <summary>Only the city's manager decides escalations; the super admin looks.</summary>
    public bool CanDecide => CityManagers.DecidesEscalations(Role);

    public string RoleLabel => Role switch
    {
        Statuses.AppUserRole.Manager => "Operations manager",
        Statuses.AppUserRole.Admin => "Super admin",
        Statuses.AppUserRole.Reviewer => "Reviewer",
        _ => Role,
    };

    public string Initials => string.Concat(ViewerName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Where(w => !w.EndsWith('.')).Take(2).Select(w => char.ToUpperInvariant(w[0])));

    /// <summary>What the page script reads (camelCase JSON in a script tag).</summary>
    public object Data => new
    {
        municipalityId = Map.MunicipalityId,
        role = Role,
        canAssign = CanAssign,
        canDecide = CanDecide,
        now = Map.Now,
        crews = Map.Crews,
        reports = Map.Reports,
    };
}
