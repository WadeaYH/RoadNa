using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class WorkCostConfiguration : IEntityTypeConfiguration<WorkCost>
{
    public void Configure(EntityTypeBuilder<WorkCost> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("work_cost", t =>
        {
            t.HasCheckConstraint("CK_work_cost_kind", "[kind] IN ('labour','materials','equipment')");
            t.HasCheckConstraint("CK_work_cost_amount", "[amount] >= 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
        b.Property(x => x.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(200);
        b.Property(x => x.RecordedById).HasColumnName("recorded_by_id");
        b.Property(x => x.RecordedAt).HasColumnName("recorded_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_work_cost_work_order_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RecordedBy).WithMany().HasForeignKey(x => x.RecordedById).HasConstraintName("FK_work_cost_recorded_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
