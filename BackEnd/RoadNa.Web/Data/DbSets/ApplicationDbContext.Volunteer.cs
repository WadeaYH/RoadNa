using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data;

// Volunteer work ("volunteer" group in the database design).
public partial class ApplicationDbContext
{
    public DbSet<VolunteerPolicy> VolunteerPolicies => Set<VolunteerPolicy>();
    public DbSet<VolunteerSignature> VolunteerSignatures => Set<VolunteerSignature>();
    public DbSet<VolunteerAd> VolunteerAds => Set<VolunteerAd>();
    public DbSet<VolunteerApplication> VolunteerApplications => Set<VolunteerApplication>();
    public DbSet<VolunteerOffer> VolunteerOffers => Set<VolunteerOffer>();
    public DbSet<VolunteerThing> VolunteerThings => Set<VolunteerThing>();
    public DbSet<VolunteerThingPhoto> VolunteerThingPhotos => Set<VolunteerThingPhoto>();
    public DbSet<VolunteerThingCheck> VolunteerThingChecks => Set<VolunteerThingCheck>();
    public DbSet<VolunteerThingProblem> VolunteerThingProblems => Set<VolunteerThingProblem>();
    public DbSet<VolunteerFit> VolunteerFits => Set<VolunteerFit>();
    public DbSet<VolunteerProfile> VolunteerProfiles => Set<VolunteerProfile>();
    public DbSet<VolunteerProfileCity> VolunteerProfileCities => Set<VolunteerProfileCity>();
    public DbSet<FreeTime> FreeTimes => Set<FreeTime>();
    public DbSet<FreeTimeDate> FreeTimeDates => Set<FreeTimeDate>();
}
