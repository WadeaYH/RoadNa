using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class DeadlineExtensionConfiguration : IEntityTypeConfiguration<DeadlineExtension>
{
    public void Configure(EntityTypeBuilder<DeadlineExtension> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("deadline_extension", t =>
        {
            t.HasCheckConstraint("CK_deadline_extension_reason", "[reason] IN ('materials','weather','emergency','access','other')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.ExtendedById).HasColumnName("extended_by_id");
        b.Property(x => x.NewDueAt).HasColumnName("new_due_at");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(30).IsRequired();
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(300);
        b.Property(x => x.ResidentsTold).HasColumnName("residents_told").HasDefaultValue(true).HasSentinel(true);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_deadline_extension_work_order_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ExtendedBy).WithMany().HasForeignKey(x => x.ExtendedById).HasConstraintName("FK_deadline_extension_extended_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
