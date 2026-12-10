using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Views;

namespace RoadNa.Web.Data;

// Read-only SQL views ("worked-out figures" in the database design).
public partial class ApplicationDbContext
{
    public DbSet<DepartmentMoneyRow> DepartmentMoney => Set<DepartmentMoneyRow>();
    public DbSet<WorkOrderDueRow> WorkOrderDue => Set<WorkOrderDueRow>();
    public DbSet<TeamStatusRow> TeamStatus => Set<TeamStatusRow>();
    public DbSet<VolunteerAdPlacesRow> VolunteerAdPlaces => Set<VolunteerAdPlacesRow>();
    public DbSet<ReportClosedRow> ReportClosed => Set<ReportClosedRow>();
}
