using RoadNa.Web.Data.Entities;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Common;

/// <summary>Writes the two history tables: report_event (what the resident can follow) and work_order_event (what the crew did).</summary>
public interface IHistory
{
    void RecordReport(Report report, int? actorId, string eventType, string? note = null);
    void RecordWork(WorkOrder order, int? actorId, string step, string? note = null);
}

public sealed class History(IRepository<ReportEvent> reportEvents, IRepository<WorkOrderEvent> workEvents, TimeProvider clock) : IHistory
{
    // The entities are linked by navigation (not by id) so a brand-new report can get its first event in the same save.
    public void RecordReport(Report report, int? actorId, string eventType, string? note = null) =>
        reportEvents.Add(new ReportEvent { Report = report, ActorId = actorId, EventType = eventType, Note = Short(note), CreatedAt = clock.GetUtcNow().UtcDateTime });

    public void RecordWork(WorkOrder order, int? actorId, string step, string? note = null) =>
        workEvents.Add(new WorkOrderEvent { WorkOrder = order, ActorId = actorId, Step = step, Note = Short(note), CreatedAt = clock.GetUtcNow().UtcDateTime });

    // The note columns hold 300 characters.
    private static string? Short(string? text) => text is { Length: > 300 } ? text[..300] : text;
}
