using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VehiclePositionConfiguration : IEntityTypeConfiguration<VehiclePosition>
{
    public void Configure(EntityTypeBuilder<VehiclePosition> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("vehicle_position");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.VehicleId).HasColumnName("vehicle_id");
        b.Property(x => x.Lat).HasColumnName("lat").HasColumnType("decimal(9,6)");
        b.Property(x => x.Lng).HasColumnName("lng").HasColumnType("decimal(9,6)");
        b.Property(x => x.Heading).HasColumnName("heading");
        b.Property(x => x.SpeedKmh).HasColumnName("speed_kmh");
        b.Property(x => x.RecordedAt).HasColumnName("recorded_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.VehicleId, x.RecordedAt }).IsDescending(false, true).HasDatabaseName("IX_vehicle_position_latest");
        b.HasOne(x => x.Vehicle).WithMany().HasForeignKey(x => x.VehicleId).HasConstraintName("FK_vehicle_position_vehicle_id").OnDelete(DeleteBehavior.Restrict);
    }
}
