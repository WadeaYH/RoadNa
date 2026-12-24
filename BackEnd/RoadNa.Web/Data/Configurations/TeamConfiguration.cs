using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("team");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.Property(x => x.LeaderId).HasColumnName("leader_id");
        b.Property(x => x.SupervisorId).HasColumnName("supervisor_id");
        b.Property(x => x.VehicleId).HasColumnName("vehicle_id");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
        b.Property(x => x.ClosedAt).HasColumnName("closed_at");
        b.Property(x => x.ClosedById).HasColumnName("closed_by");
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ClosedById).HasConstraintName("FK_team_closed_by").OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.VehicleId).IsUnique().HasDatabaseName("UQ_team_vehicle_id");
        b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).HasConstraintName("FK_team_department_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Leader).WithMany().HasForeignKey(x => x.LeaderId).HasConstraintName("FK_team_leader_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Supervisor).WithMany().HasForeignKey(x => x.SupervisorId).HasConstraintName("FK_team_supervisor_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Vehicle).WithMany().HasForeignKey(x => x.VehicleId).HasConstraintName("FK_team_vehicle_id").OnDelete(DeleteBehavior.Restrict);
    }
}
