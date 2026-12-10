using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface IEscalationRepository : IRepository<Escalation>
{
    /// <summary>The escalation of an order that has no decision yet, or null.</summary>
    Task<Escalation?> FindOpenForOrderAsync(int workOrderId);
    /// <summary>What is waiting for a manager's decision, oldest first.</summary>
    Task<List<Escalation>> ListOpenForManagerAsync(int managerId);
}

public sealed class EscalationRepository(ApplicationDbContext db) : Repository<Escalation>(db), IEscalationRepository
{
    public Task<Escalation?> FindOpenForOrderAsync(int workOrderId) =>
        Set.Where(e => e.WorkOrderId == workOrderId && !Db.EscalationDecisions.Any(d => d.EscalationId == e.Id)).FirstOrDefaultAsync();

    public Task<List<Escalation>> ListOpenForManagerAsync(int managerId) =>
        Set.Where(e => e.SentToId == managerId && !Db.EscalationDecisions.Any(d => d.EscalationId == e.Id))
            .OrderBy(e => e.RaisedAt).ToListAsync();
}
