using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data;

// Cities, people and teams ("org" group in the database design).
public partial class ApplicationDbContext
{
    public DbSet<Municipality> Municipalities => Set<Municipality>();
    public DbSet<Depot> Depots => Set<Depot>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<DepartmentCategory> DepartmentCategories => Set<DepartmentCategory>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<UserSetting> UserSettings => Set<UserSetting>();
    public DbSet<SignUpCode> SignUpCodes => Set<SignUpCode>();
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<VehiclePhoto> VehiclePhotos => Set<VehiclePhoto>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamShift> TeamShifts => Set<TeamShift>();
    public DbSet<CrewHistory> CrewHistory => Set<CrewHistory>();
    public DbSet<VehiclePosition> VehiclePositions => Set<VehiclePosition>();
}
