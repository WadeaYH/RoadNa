using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Figures;

/// <summary>An escalation waiting for the manager, shown on the report it is about.</summary>
public sealed record MapEscalation(int Id, string Order, string By, string Quote, int Minutes, DateTime DueAt);

/// <summary>
/// A crew on the map. <see cref="Kind"/> picks the colour and the van model (roads, lighting, sanitation, parks, drainage);
/// <see cref="Plan"/> is its open jobs as report numbers, in route order.
/// </summary>
public sealed record MapCrew(
    int Id, int MunicipalityId, string Name, string Kind, string Vehicle, string? Plate,
    string Leader, IReadOnlyList<string> Members, string Supervisor, string Dept, IReadOnlyList<string> Plan, string? Doing);

/// <summary>A report on the map. <see cref="Status"/> is the map's word: review, waiting, progress, check or fixed.</summary>
public sealed record MapPin(
    int Id, string Ref, int MunicipalityId, string Title, string Place, string Dept, decimal Lat, decimal Lng,
    string Status, string Priority, string Category, DateTime CreatedAt, MapEscalation? Escalation);

/// <summary>
/// Everything the live map and City mode draw. <see cref="MunicipalityId"/> is the viewer's city
/// (null for the super admin, who sees every city).
/// </summary>
public sealed record LiveMapData(int? MunicipalityId, IReadOnlyList<MapCrew> Crews, IReadOnlyList<MapPin> Reports, DateTime Now);

public interface ILiveMapService
{
    Task<LiveMapData> GetAsync(int viewerId, int? municipalityId);
}

/// <summary>Real crews, jobs, reports and escalations for the map views. Van positions are still simulated on the page: no vehicle sends GPS yet.</summary>
public sealed class LiveMapService(ILiveMapRepository map, IOverviewRepository overview, IRepository<WorkOrder> workOrders, TimeProvider clock) : ILiveMapService
{
    public async Task<LiveMapData> GetAsync(int viewerId, int? municipalityId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var escalations = (await overview.ListEscalationsAsync(viewerId))
            .GroupBy(e => e.Reference).ToDictionary(g => g.Key, g => g.First());
        // The deadline of each escalated job: "extend" moves it on from there.
        var codes = escalations.Values.Select(e => e.Code).ToList();
        var due = codes.Count == 0 ? new Dictionary<string, DateTime>()
            : (await workOrders.ListAsync(w => codes.Contains(w.Code))).ToDictionary(w => w.Code, w => w.DueAt);

        var crews = (await map.ListCrewsAsync()).Select(c =>
        {
            var kind = KindOf(c.Department);
            return new MapCrew(c.TeamId, c.MunicipalityId, c.Name, kind, c.VehicleKind ?? DefaultVehicle(kind), c.Plate,
                c.Leader, c.Members, c.Supervisor, c.Department, c.Plan, c.Doing);
        }).ToList();

        var pins = (await map.ListPinsAsync(now.AddDays(-7), 500)).Select(p =>
        {
            var esc = escalations.GetValueOrDefault(p.Reference);
            return new MapPin(p.Id, p.Reference, p.MunicipalityId, p.Title, p.Area ?? p.Address ?? "", p.Department, p.Lat, p.Lng,
                StatusOf(p.Stage), p.Priority, p.Category, p.CreatedAt,
                esc is null ? null : new MapEscalation(esc.Id, esc.Code, esc.RaisedByName, esc.Reason, (int)Math.Max(0, (now - esc.RaisedAt).TotalMinutes),
                    due.GetValueOrDefault(esc.Code, now)));
        }).ToList();

        return new LiveMapData(municipalityId, crews, pins, now);
    }

    /// <summary>The map's five stages: a job given to a crew counts as "crew on it" until the supervisor checks it.</summary>
    public static string StatusOf(string stage) => stage switch
    {
        Statuses.ReportStage.Review => "review",
        Statuses.ReportStage.Waiting => "waiting",
        Statuses.ReportStage.Assigned or Statuses.ReportStage.InProgress => "progress",
        Statuses.ReportStage.Checking => "check",
        _ => "fixed",
    };

    /// <summary>The crew's trade, read from its department's name (the colour and van model on the map).</summary>
    public static string KindOf(string department)
    {
        var d = department.ToLowerInvariant();
        if (d.Contains("light")) return "lighting";
        if (d.Contains("sanit") || d.Contains("waste") || d.Contains("clean")) return "sanitation";
        if (d.Contains("park") || d.Contains("tree") || d.Contains("green")) return "parks";
        if (d.Contains("drain") || d.Contains("water") || d.Contains("sewer")) return "drainage";
        return "roads";
    }

    public static string DefaultVehicle(string kind) => kind switch
    {
        "lighting" => Statuses.VehicleKind.Bucket,
        "sanitation" or "parks" => Statuses.VehicleKind.Compactor,
        "drainage" => Statuses.VehicleKind.Jetter,
        _ => Statuses.VehicleKind.Patch,
    };
}
