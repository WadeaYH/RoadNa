using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data;

// Money and service levels ("money" group in the database design).
public partial class ApplicationDbContext
{
    public DbSet<SlaTarget> SlaTargets => Set<SlaTarget>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<WorkCost> WorkCosts => Set<WorkCost>();
    public DbSet<BudgetTransfer> BudgetTransfers => Set<BudgetTransfer>();
}
