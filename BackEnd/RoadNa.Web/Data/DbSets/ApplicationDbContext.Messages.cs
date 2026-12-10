using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data;

// Messages ("messages" group in the database design).
public partial class ApplicationDbContext
{
    public DbSet<Notification> Notifications => Set<Notification>();
}
