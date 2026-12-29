using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Figures;

/// <summary>An escalation waiting for the manager, shown on the report it is about.</summary>
public sealed record MapEscalation(int Id, string Order, string By, string Quote, int Minutes, DateTime DueAt);

/// <summary>
/// A crew on the map. <see cref="Kind"/> picks the colour and the van model (roads, lighting, sanitation, parks, drainage);
/// <see cref="Plan"/> is its open jobs as report numbers, in the order of <see cref="CrewOrder"/>. <see cref="Emergency"/> is the critical
/// report it has not set out for yet: such a crew takes no other job.
/// </summary>
public sealed record MapCrew(
    int Id, int MunicipalityId, string Name, string Kind, string? Vehicle, string? Plate,
    string Leader, IReadOnlyList<string> Members, string Supervisor, string Dept, IReadOnlyList<string> Plan, string? Doing, string? Emergency, string? VehicleNote);

/// <summary>
/// A report on the map. <see cref="Status"/> is the map's word: review, waiting, progress, check or fixed.
/// <see cref="Icon"/> is the picture of what is broken. <see cref="Late"/>: its job is past the deadline, or no crew
/// has it although the city's time to respond is over. <see cref="DueAt"/>: the deadline of a job that is with a crew.
/// <see cref="PhotoAsk"/>: the reviewer asked the resident for a photo (only while it is to review).
/// </summary>
public sealed record MapPin(
    int Id, string Ref, int MunicipalityId, string Title, string Place, string Dept, decimal Lat, decimal Lng,
    string Status, string Priority, string Category, string Icon, bool Late, bool FixedToday, DateTime CreatedAt, DateTime? ClosedAt, MapEscalation? Escalation, int? JobId = null,
    DateTime? DueAt = null, PhotoAskNote? PhotoAsk = null);

/// <summary>A kind of problem a map can be narrowed to.</summary>
public sealed record MapKind(int Id, string Name);

/// <summary>
/// The pins of a map. <see cref="Total"/> is how many reports there are to show, which is more than the list when the
/// map is full. <see cref="Kind"/> is the kind of problem it was narrowed to, if any.
/// </summary>
public sealed record MapPins(IReadOnlyList<MapPin> Items, int Total, int Open, int? Kind, IReadOnlyList<MapKind> Kinds)
{
    public static readonly MapPins None = new([], 0, 0, null, []);
    /// <summary>The map has to say something: it is full, or it shows one kind only.</summary>
    public bool Narrowed => Total > Items.Count || Kind is not null;
}

/// <summary>
/// Everything the live map and City mode draw. <see cref="MunicipalityId"/> is the viewer's city
/// (null for the super admin, who sees every city).
/// </summary>
public sealed record LiveMapData(int? MunicipalityId, IReadOnlyList<MapCrew> Crews, IReadOnlyList<MapPin> Reports, DateTime Now,
    // The same pins with how many there are in all; the pages read it, their scripts read Reports.
    [property: System.Text.Json.Serialization.JsonIgnore] MapPins Pins);

public interface ILiveMapService
{
    Task<LiveMapData> GetAsync(int viewerId, int? municipalityId, int? kind = null);
    /// <summary>The open reports and the ones fixed in the last <see cref="MapRules.FixedDays"/> days, the same for every map.</summary>
    Task<MapPins> ListPinsAsync(int viewerId = 0, int? kind = null);
}

/// <summary>Real crews, jobs, reports and escalations for the map views. Van positions are still simulated on the page: no vehicle sends GPS yet.</summary>
public sealed class LiveMapService(
    ILiveMapRepository map, IOverviewRepository overview, IFigureRepository figures, IWorkOrderRepository workOrders,
    IRepository<SlaTarget> targets, IRepository<Category> categories, INotificationRepository notes, ICrewOrderService crewOrder, TimeProvider clock) : ILiveMapService
{
    public async Task<LiveMapData> GetAsync(int viewerId, int? municipalityId, int? kind = null)
    {
        var turns = await crewOrder.GetAsync();
        var crews = (await map.ListCrewsAsync()).Select(c =>
        {
            var jobs = turns.InOrder(c.Jobs, j => j.OrderId);   // the job the crew is on comes first, then the next ones
            var trade = KindOf(c.Department);
            return new MapCrew(c.TeamId, c.MunicipalityId, c.Name, trade, c.VehicleKind, c.Plate,   // no vehicle: null, and the maps draw the crew on foot
                c.Leader, c.Members, c.Supervisor, c.Department, jobs.Select(j => j.Reference).ToList(), jobs.FirstOrDefault()?.Status,
                jobs.FirstOrDefault(j => j is { Status: Statuses.WorkOrderStatus.Assigned, Priority: Statuses.ReportPriority.Critical })?.Reference,
                VehicleNote: c.HasWorkingVehicle ? null : CrewRules.NoVehicleLabel);
        }).ToList();
        var pins = await ListPinsAsync(viewerId, kind);
        return new LiveMapData(municipalityId, crews, pins.Items, clock.GetUtcNow().UtcDateTime, pins);
    }

    public async Task<MapPins> ListPinsAsync(int viewerId = 0, int? kind = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = AmmanTime.DayStart(now);
        var escalations = (await overview.ListEscalationsAsync(viewerId))
            .GroupBy(e => e.Reference).ToDictionary(g => g.Key, g => g.First());
        // The deadline of each escalated job: "extend" moves it on from there.
        var codes = escalations.Values.Select(e => e.Code).ToList();
        var due = codes.Count == 0 ? new Dictionary<string, DateTime>()
            : await DeadlinesAsync(codes);

        // Two rules, and the pages use two words (js/map-pins.js): a job past its deadline is "late", as on the dashboard and Deadlines;
        // a report no crew has yet waits "too long" after the city's time to respond.
        var lateJobs = (await figures.ListOverdueAsync(now)).Select(o => o.ReportId).ToHashSet();
        var respond = (await targets.ListAsync()).ToDictionary(t => (t.MunicipalityId, t.Priority), t => (int)t.RespondHours);

        var (rows, total, open) = await map.ListPinsAsync(now.AddDays(-MapRules.FixedDays), MapRules.Pins, kind);
        var kinds = (await categories.ListAsync()).OrderBy(c => c.Name).Select(c => new MapKind(c.Id, c.Name)).ToList();
        var withCrew = rows.Where(p => p.JobId is not null && StatusOf(p.Stage) == "progress").Select(p => p.JobId!.Value).ToList();
        var deadlines = withCrew.Count == 0 ? [] : await workOrders.ListDeadlinesAsync(withCrew);
        var asks = await notes.ListPhotoAsksAsync(rows.Where(p => p.Stage == Statuses.ReportStage.Review).Select(p => p.Id).ToList());
        var pins = rows.Select(p =>
        {
            var esc = escalations.GetValueOrDefault(p.Reference);
            var status = StatusOf(p.Stage);
            var late = lateJobs.Contains(p.Id) || (status is "review" or "waiting"
                && p.CreatedAt.AddHours(respond.GetValueOrDefault((p.MunicipalityId, p.Priority), SlaService.DefaultRespondHours)) < now);
            return new MapPin(p.Id, p.Reference, p.MunicipalityId, p.Title, p.Area ?? p.Address ?? "", p.Department, p.Lat, p.Lng,
                status, p.Priority, p.Category, CategoryLook.Icon(p.Category), late, FixedToday: p.ClosedAt >= today, p.CreatedAt, status == "fixed" ? p.ClosedAt : null,
                esc is null ? null : new MapEscalation(esc.Id, esc.Code, esc.RaisedByName, esc.Reason, (int)Math.Max(0, (now - esc.RaisedAt).TotalMinutes),
                    due.GetValueOrDefault(esc.Code, now)), p.JobId,
                p.JobId is int job && deadlines.TryGetValue(job, out var dueAt) ? dueAt : null, PhotoAskNote.From(asks.GetValueOrDefault(p.Id), now));
        }).ToList();
        return new MapPins(pins, total, open, kind, kinds);
    }

    private async Task<Dictionary<string, DateTime>> DeadlinesAsync(List<string> codes)
    {
        var jobs = await workOrders.ListAsync(w => codes.Contains(w.Code));
        var due = await workOrders.ListDeadlinesAsync(jobs.Select(w => w.Id).ToList());
        return jobs.ToDictionary(w => w.Code, w => due.GetValueOrDefault(w.Id, w.DueAt));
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
