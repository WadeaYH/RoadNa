using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class CrewHistoryConfiguration : IEntityTypeConfiguration<CrewHistory>
{
    public void Configure(EntityTypeBuilder<CrewHistory> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("crew_history");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.ChangedAt).HasColumnName("changed_at");
        b.Property(x => x.ChangedById).HasColumnName("changed_by");
        b.Property(x => x.What).HasColumnName("what").HasMaxLength(30).IsRequired();
        b.Property(x => x.TeamId).HasColumnName("team_id");
        b.Property(x => x.VehicleId).HasColumnName("vehicle_id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.OldValue).HasColumnName("old_value").HasMaxLength(200);
        b.Property(x => x.NewValue).HasColumnName("new_value").HasMaxLength(200);
        b.HasIndex(x => new { x.TeamId, x.ChangedAt }).HasDatabaseName("IX_crew_history_team_id_changed_at");
        b.HasIndex(x => new { x.VehicleId, x.ChangedAt }).HasDatabaseName("IX_crew_history_vehicle_id_changed_at");
        b.HasOne<Municipality>().WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_crew_history_municipality_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ChangedById).HasConstraintName("FK_crew_history_changed_by").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId).HasConstraintName("FK_crew_history_team_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Vehicle>().WithMany().HasForeignKey(x => x.VehicleId).HasConstraintName("FK_crew_history_vehicle_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_crew_history_user_id").OnDelete(DeleteBehavior.Restrict);
    }
}
