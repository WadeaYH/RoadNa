using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data;

// The documents the staff AI chat reads and the daily analysis ("ai" group in the database design).
public partial class ApplicationDbContext
{
    public DbSet<AiDocument> AiDocuments => Set<AiDocument>();
    public DbSet<AiDocumentRole> AiDocumentRoles => Set<AiDocumentRole>();
    public DbSet<AiBriefing> AiBriefings => Set<AiBriefing>();
    public DbSet<AiDocumentCity> AiDocumentCities => Set<AiDocumentCity>();
}
