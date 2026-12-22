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
    public DbSet<VolunteerProfile> VolunteerProfiles => Set<VolunteerProfile>();
    public DbSet<VolunteerProfileCity> VolunteerProfileCities => Set<VolunteerProfileCity>();
}
