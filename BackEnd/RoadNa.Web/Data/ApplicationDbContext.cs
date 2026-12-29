using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Data;

/// <summary>
/// The database. It is split into partial files so each group of tables has its own file:
/// the sets live in Data/DbSets, the table mappings in Data/Configurations, the classes in Data/Entities.
/// It is also the ASP.NET Identity store: accounts live in app_user and passkeys in user_passkey.
/// </summary>
public partial class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ICurrentUser? currentUser = null)
    : IdentityUserContext<AppUser, int>(options)
{
    // The city of the signed-in person. Seeders and other code that runs outside a request have none.
    private int? CurrentMunicipalityId => currentUser?.MunicipalityId;
    private int? CurrentUserId => currentUser?.UserId;
    // Only a resident: staff numbers must never count a report that a staff member sent in another city.
    private int? CurrentResidentId => currentUser?.ResidentId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // RoadNa signs in with a password or a passkey only, so these three Identity tables are not created.
        modelBuilder.Ignore<IdentityUserClaim<int>>();
        modelBuilder.Ignore<IdentityUserLogin<int>>();
        modelBuilder.Ignore<IdentityUserToken<int>>();

        // Every IEntityTypeConfiguration in Data/Configurations is picked up automatically.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
        Repositories.NameSearch.Register(modelBuilder);   // searching names, as the dropdowns do

        AddCityFilters(modelBuilder);
    }

    /// <summary>
    /// A person who belongs to a city sees only that city's rows. The super admin (no city) and code that runs
    /// without a signed-in person (seeders, the first sign-in) see everything.
    /// Volunteer ads are left out on purpose: residents of every city can see them. What the AI says about an ad (volunteer_fit) names no person and goes with the ad.
    /// </summary>
    private void AddCityFilters(ModelBuilder modelBuilder)
    {
        // A person can always see their own account (the super admin belongs to no city but works inside one).
        modelBuilder.Entity<AppUser>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId || x.Id == CurrentUserId);
        // A resident also sees their own reports, and the jobs on them, in every city (they can report where they stand).
        // A page about ONE city must therefore name that city itself: this filter alone is not enough for a resident.
        modelBuilder.Entity<Report>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId || x.ReporterId == CurrentResidentId);
        modelBuilder.Entity<Department>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<Area>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<Depot>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<SlaTarget>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<Proposal>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<VolunteerPolicy>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<AiBriefing>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<CrewHistory>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId);
        // Teams, vehicles and work orders have no city column of their own: their city comes through the department or the report.
        modelBuilder.Entity<Team>().HasQueryFilter(x => CurrentMunicipalityId == null || x.Department.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<TeamShift>().HasQueryFilter(x => CurrentMunicipalityId == null || x.Team.Department.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<Vehicle>().HasQueryFilter(x => CurrentMunicipalityId == null || x.Department.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<VehiclePhoto>().HasQueryFilter(x => CurrentMunicipalityId == null || x.Vehicle.Department.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<WorkOrder>().HasQueryFilter(x => CurrentMunicipalityId == null || x.Report.MunicipalityId == CurrentMunicipalityId || x.Report.ReporterId == CurrentResidentId);
        // The messages about a job are for the staff of its city: a resident who reported it there never gets them (Services/Work/JobMessageService says who of the staff does).
        modelBuilder.Entity<JobMessage>().HasQueryFilter(x => CurrentMunicipalityId == null || x.WorkOrder.Report.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<JobMessageRead>().HasQueryFilter(x => CurrentMunicipalityId == null || x.WorkOrder.Report.MunicipalityId == CurrentMunicipalityId);
        // A resident who changes their own report in another city stops its card (the second half); only the review page of the city shows a card.
        modelBuilder.Entity<AiCard>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId || x.Report!.ReporterId == CurrentResidentId);
        // A chat with the AI, and what "For you" counts, belong to one person: nobody else reads them, not the manager and not the super admin.
        // Only code without a signed-in person (the workers) gets past the first half.
        modelBuilder.Entity<AiChat>().HasQueryFilter(x => (CurrentUserId == null || x.UserId == CurrentUserId) && (CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId));
        modelBuilder.Entity<AiChatMessage>().HasQueryFilter(x => (CurrentUserId == null || x.Chat.UserId == CurrentUserId) && (CurrentMunicipalityId == null || x.Chat.MunicipalityId == CurrentMunicipalityId));
        modelBuilder.Entity<AiChatSource>().HasQueryFilter(x => (CurrentUserId == null || x.Message.Chat.UserId == CurrentUserId) && (CurrentMunicipalityId == null || x.Message.Chat.MunicipalityId == CurrentMunicipalityId));
        modelBuilder.Entity<UserActivity>().HasQueryFilter(x => (CurrentUserId == null || x.UserId == CurrentUserId) && (CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId));
        modelBuilder.Entity<ForYouCard>().HasQueryFilter(x => (CurrentUserId == null || x.UserId == CurrentUserId) && (CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId));
        modelBuilder.Entity<VolunteerOffer>().HasQueryFilter(x => CurrentMunicipalityId == null || x.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<VolunteerThing>().HasQueryFilter(x => CurrentMunicipalityId == null || x.Offer.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<VolunteerThingPhoto>().HasQueryFilter(x => CurrentMunicipalityId == null || x.Thing.Offer.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<VolunteerThingCheck>().HasQueryFilter(x => CurrentMunicipalityId == null || x.Thing.Offer.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<VolunteerThingProblem>().HasQueryFilter(x => CurrentMunicipalityId == null || x.Check.Thing.Offer.MunicipalityId == CurrentMunicipalityId);
        // The times of an offer stay in the offer's city. Those of a profile are read by every city the person chose (VolunteerProfileRepository checks that).
        modelBuilder.Entity<FreeTime>().HasQueryFilter(x => CurrentMunicipalityId == null || x.OfferId == null || x.Offer!.MunicipalityId == CurrentMunicipalityId);
        modelBuilder.Entity<FreeTimeDate>().HasQueryFilter(x => CurrentMunicipalityId == null || x.FreeTime.OfferId == null || x.FreeTime.Offer!.MunicipalityId == CurrentMunicipalityId);
    }
}
