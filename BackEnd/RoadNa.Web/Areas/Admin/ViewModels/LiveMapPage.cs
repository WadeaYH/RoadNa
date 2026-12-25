using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>
/// The live map and City mode read the same real data: crews with their open jobs, report pins and escalations.
/// <see cref="CanAssign"/> is true for the reviewer, who gives reports to crews. The manager decides escalations and
/// only watches the crews; the super admin looks.
/// </summary>
public sealed record LiveMapPage(LiveMapData Map, string Role, string ViewerName, bool CanAssign, IReadOnlyList<MapCity> Cities)
{
    public string ClassicHome => CanAssign ? "/admin/review-assign" : "/admin/dashboard";

    /// <summary>Only the city's manager decides escalations; the super admin looks.</summary>
    public bool CanDecide => CityManagers.DecidesEscalations(Role);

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
        cities = Cities,
    };
}
