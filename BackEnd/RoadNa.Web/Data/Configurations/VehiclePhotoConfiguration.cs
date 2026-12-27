using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VehiclePhotoConfiguration : IEntityTypeConfiguration<VehiclePhoto>
{
    public void Configure(EntityTypeBuilder<VehiclePhoto> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("vehicle_photo", t => t.HasCheckConstraint("CK_vehicle_photo_kind", "[kind] IN ('vehicle','plate')"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.VehicleId).HasColumnName("vehicle_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
        b.Property(x => x.FileKey).HasColumnName("file_key").HasMaxLength(40).IsRequired();
        b.Property(x => x.AddedAt).HasColumnName("added_at");
        b.Property(x => x.AddedById).HasColumnName("added_by");
        b.HasIndex(x => x.VehicleId).HasDatabaseName("IX_vehicle_photo_vehicle_id");
        b.HasIndex(x => x.VehicleId, "one_plate").IsUnique().HasFilter("[kind] = 'plate'").HasDatabaseName("UX_vehicle_photo_one_plate");
        b.HasOne(x => x.Vehicle).WithMany(v => v.Photos).HasForeignKey(x => x.VehicleId).HasConstraintName("FK_vehicle_photo_vehicle_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AddedById).HasConstraintName("FK_vehicle_photo_added_by").OnDelete(DeleteBehavior.Restrict);
    }
}
