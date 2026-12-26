using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data;

// Field work ("work" group in the database design).
public partial class ApplicationDbContext
{
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<WorkOrderEvent> WorkOrderEvents => Set<WorkOrderEvent>();
    public DbSet<WorkPhoto> WorkPhotos => Set<WorkPhoto>();
    public DbSet<WorkNote> WorkNotes => Set<WorkNote>();
    public DbSet<JobMessage> JobMessages => Set<JobMessage>();
    public DbSet<JobMessageRead> JobMessageReads => Set<JobMessageRead>();
    public DbSet<WorkCheck> WorkChecks => Set<WorkCheck>();
    public DbSet<DeadlineExtension> DeadlineExtensions => Set<DeadlineExtension>();
    public DbSet<Escalation> Escalations => Set<Escalation>();
    public DbSet<EscalationDecision> EscalationDecisions => Set<EscalationDecision>();
}
