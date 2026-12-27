using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class WorkPhotoConfiguration : IEntityTypeConfiguration<WorkPhoto>
{
    public void Configure(EntityTypeBuilder<WorkPhoto> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("work_photo", t =>
        {
            t.HasCheckConstraint("CK_work_photo_kind", "[kind] IN ('before','after')");
            t.HasCheckConstraint("CK_work_photo_public", "([public_at] IS NULL AND [public_by_id] IS NULL) OR ([public_at] IS NOT NULL AND [public_by_id] IS NOT NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.TakenById).HasColumnName("taken_by_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(8).IsRequired();
        b.Property(x => x.Url).HasColumnName("url").HasMaxLength(300).IsRequired();
        b.Property(x => x.TakenAt).HasColumnName("taken_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.PublicAt).HasColumnName("public_at");
        b.Property(x => x.PublicById).HasColumnName("public_by_id");
        b.HasOne(x => x.PublicBy).WithMany().HasForeignKey(x => x.PublicById).HasConstraintName("FK_work_photo_public_by_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_work_photo_work_order_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.TakenBy).WithMany().HasForeignKey(x => x.TakenById).HasConstraintName("FK_work_photo_taken_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
