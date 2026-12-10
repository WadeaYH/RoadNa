using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The operations map: report pins coloured by where they are in the flow, and the newest position of each crew vehicle.</summary>
public sealed record OpsMapPage(OpsMapData Map, string Role, DateTime Now)
{
    /// <summary>The five pin colours of the map. Assigned and in-progress reports share one.</summary>
    public static string StatusOf(string stage) => stage switch
    {
        Statuses.ReportStage.Review => "review",
        Statuses.ReportStage.Waiting => "waiting",
        Statuses.ReportStage.Assigned or Statuses.ReportStage.InProgress => "progress",
        Statuses.ReportStage.Checking => "check",
        _ => "fixed",
    };

    /// <summary>Which pins each role sees first. Anyone can switch layers on and off.</summary>
    public string[] StartStatuses => Role switch
    {
        Statuses.AppUserRole.Reviewer => ["review", "waiting"],
        Statuses.AppUserRole.Supervisor => ["waiting", "progress", "check"],
        _ => ["review", "waiting", "progress", "check", "fixed"],
    };

    public bool StartWithTeams => Role != Statuses.AppUserRole.Reviewer;

    public string Blurb => Role switch
    {
        Statuses.AppUserRole.Reviewer => "New reports to review and the ones waiting for a team.",
        Statuses.AppUserRole.Supervisor => "The work in progress and the work waiting to be checked.",
        _ => "Where problems are and who is on them.",
    };

    public object Data => new
    {
        startStatuses = StartStatuses,
        startWithTeams = StartWithTeams,
        reports = Map.Reports.Select(r => new
        {
            id = r.Id, reference = r.Reference, title = r.Title, lat = r.Lat, lng = r.Lng, status = StatusOf(r.Stage), priority = r.Priority,
            place = r.Area ?? r.Address ?? "", reported = AmmanTime.Label(r.CreatedAt, Now),
        }),
        teams = Map.Vehicles.Select(v => new { id = v.VehicleId, name = v.TeamName ?? v.Plate, plate = v.Plate, kind = v.Kind, lat = v.Lat, lng = v.Lng, seen = AmmanTime.Label(v.RecordedAt, Now) }),
    };
}
