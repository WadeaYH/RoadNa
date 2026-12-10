using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data;

// Resident reports ("reports" group in the database design).
public partial class ApplicationDbContext
{
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportPhoto> ReportPhotos => Set<ReportPhoto>();
    public DbSet<ReportFlag> ReportFlags => Set<ReportFlag>();
    public DbSet<ReportEvent> ReportEvents => Set<ReportEvent>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<ReportVote> ReportVotes => Set<ReportVote>();
    public DbSet<ReportFollow> ReportFollows => Set<ReportFollow>();
    public DbSet<Rating> Ratings => Set<Rating>();
    public DbSet<ReopenRequest> ReopenRequests => Set<ReopenRequest>();
}
