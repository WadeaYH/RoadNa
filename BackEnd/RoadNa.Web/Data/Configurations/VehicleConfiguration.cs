using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("vehicle", t =>
        {
            t.HasCheckConstraint("CK_vehicle_kind", "[kind] IN ('patch','bucket','compactor','jetter','van')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.Property(x => x.Plate).HasColumnName("plate").HasMaxLength(20).IsRequired();
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
        b.Property(x => x.OutOfWorkAt).HasColumnName("out_of_work_at");
        b.Property(x => x.OutOfWorkReason).HasColumnName("out_of_work_reason").HasMaxLength(200);
        b.HasIndex(x => x.Plate).IsUnique().HasDatabaseName("UQ_vehicle_plate");
        b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).HasConstraintName("FK_vehicle_department_id").OnDelete(DeleteBehavior.Restrict);
    }
}
