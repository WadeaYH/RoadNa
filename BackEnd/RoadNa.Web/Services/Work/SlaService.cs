using RoadNa.Web.Data.Entities;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Work;

/// <summary>Turns a city's promise (sla_target) into a due date.</summary>
public interface ISlaService
{
    /// <summary>When the repair of a report of this priority is due if the work starts now.</summary>
    Task<DateTime> FixDueAsync(int municipalityId, string priority);
    /// <summary>When someone must have answered (used when a repair is reopened).</summary>
    Task<DateTime> RespondDueAsync(int municipalityId, string priority);
}

public sealed class SlaService(IRepository<SlaTarget> targets, IVisitorReportRepository visitors, TimeProvider clock) : ISlaService
{
    // A city that has not set its SLA yet gets these, so a work order always has a due date.
    private const int DefaultFixHours = 72;
    public const int DefaultRespondHours = 24;

    public async Task<DateTime> FixDueAsync(int municipalityId, string priority)
    {
        var target = await targets.FirstOrDefaultAsync(t => t.MunicipalityId == municipalityId && t.Priority == priority);
        return clock.GetUtcNow().UtcDateTime.AddHours(target?.FixHours ?? DefaultFixHours);
    }

    // A resident may reopen a report in another city, so this one reads past the city filter.
    public async Task<DateTime> RespondDueAsync(int municipalityId, string priority) =>
        clock.GetUtcNow().UtcDateTime.AddHours(await visitors.GetRespondHoursAsync(municipalityId, priority) ?? DefaultRespondHours);
}
