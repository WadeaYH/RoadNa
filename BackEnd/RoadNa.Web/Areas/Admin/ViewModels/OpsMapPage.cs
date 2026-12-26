using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The operations map: report pins coloured by where they are in the flow, and the newest position of each crew vehicle.</summary>
public sealed record OpsMapPage(OpsMapData Map, string Role, int CityId, DateTime Now)
{
    /// <summary>Every open layer is on for every role. The fixed ones are off until asked for. Anyone can switch layers.</summary>
    public static readonly string[] StartStatuses = ["review", "waiting", "progress", "check"];

    public bool StartWithTeams => Role != Statuses.AppUserRole.Reviewer;

    public string Blurb => Role switch
    {
        Statuses.AppUserRole.Reviewer => "New reports to review, and the ones waiting for a crew.",
        Statuses.AppUserRole.Supervisor => "The work in progress, and the work waiting for your check.",
        _ => "Where the problems are and who is on them.",
    };

    /// <summary>Where a report opens for this role, and what the button says; nothing when the role has no page for it.</summary>
    public (string Text, string Href)? LinkFor(string status, string reference, int? jobId = null) => status switch
    {
        "review" or "waiting" => ("Open the report", $"/admin/review-assign?q={Uri.EscapeDataString(reference)}"),
        "fixed" => ("Open the archive", "/admin/archive"),
        "progress" when jobId is not null => ("Open the job", $"/admin/job/{jobId}"),
        "check" when jobId is not null && Role == Statuses.AppUserRole.Reviewer => ("Open the job", $"/admin/job/{jobId}"),
        _ when Role == Statuses.AppUserRole.Reviewer => null,
        "check" => ("Open check work", "/admin/check-work"),
        _ => ("Open deadlines", "/admin/sla-orders"),
    };

    public object Data => new
    {
        cityId = CityId,
        startStatuses = StartStatuses,
        now = Now,
        startWithTeams = StartWithTeams,
        reports = Map.Pins.Items.Select(r => new
        {
            id = r.Id, reference = r.Ref, title = r.Title, lat = r.Lat, lng = r.Lng, status = r.Status, priority = r.Priority, icon = r.Icon, late = r.Late,
            open = LinkFor(r.Status, r.Ref, r.JobId)?.Text, href = LinkFor(r.Status, r.Ref, r.JobId)?.Href, place = r.Place, reported = AmmanTime.Label(r.CreatedAt, Now), closedAt = r.ClosedAt,
        }),
        teams = Map.Vehicles.Select(v => new { id = v.VehicleId, name = v.TeamName ?? v.Plate, plate = v.Plate, kind = v.Kind, lat = v.Lat, lng = v.Lng, seen = AmmanTime.Label(v.RecordedAt, Now) }),
    };
}
