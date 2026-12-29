using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data;

// The documents the staff AI chat reads, the saved chats, the daily analysis and the "For you" cards ("ai" group in the database design).
public partial class ApplicationDbContext
{
    public DbSet<AiDocument> AiDocuments => Set<AiDocument>();
    public DbSet<AiDocumentRole> AiDocumentRoles => Set<AiDocumentRole>();
    public DbSet<AiCard> AiCards => Set<AiCard>();
    public DbSet<AiBriefing> AiBriefings => Set<AiBriefing>();
    public DbSet<AiDocumentCity> AiDocumentCities => Set<AiDocumentCity>();
    public DbSet<AiChat> AiChats => Set<AiChat>();
    public DbSet<AiChatMessage> AiChatMessages => Set<AiChatMessage>();
    public DbSet<AiChatSource> AiChatSources => Set<AiChatSource>();
    public DbSet<UserActivity> UserActivities => Set<UserActivity>();
    public DbSet<ForYouCard> ForYouCards => Set<ForYouCard>();
}
