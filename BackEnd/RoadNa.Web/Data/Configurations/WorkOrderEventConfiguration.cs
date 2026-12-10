using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class WorkOrderEventConfiguration : IEntityTypeConfiguration<WorkOrderEvent>
{
    public void Configure(EntityTypeBuilder<WorkOrderEvent> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("work_order_event", t =>
        {
            t.HasCheckConstraint("CK_work_order_event_step", "[step] IN ('assigned','reassigned','on_way','arrived','in_progress','submitted','returned')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.ActorId).HasColumnName("actor_id");
        b.Property(x => x.Step).HasColumnName("step").HasMaxLength(12).IsRequired();
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(300);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_work_order_event_work_order_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).HasConstraintName("FK_work_order_event_actor_id").OnDelete(DeleteBehavior.Restrict);
    }
}
