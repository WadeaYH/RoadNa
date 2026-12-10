using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class WorkCheckConfiguration : IEntityTypeConfiguration<WorkCheck>
{
    public void Configure(EntityTypeBuilder<WorkCheck> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("work_check", t =>
        {
            t.HasCheckConstraint("CK_work_check_decision", "[decision] IN ('approved','sent_back')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.SupervisorId).HasColumnName("supervisor_id");
        b.Property(x => x.Decision).HasColumnName("decision").HasMaxLength(10).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        b.Property(x => x.AiReassessment).HasColumnName("ai_reassessment").HasMaxLength(1000);
        b.Property(x => x.CheckedAt).HasColumnName("checked_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_work_check_work_order_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Supervisor).WithMany().HasForeignKey(x => x.SupervisorId).HasConstraintName("FK_work_check_supervisor_id").OnDelete(DeleteBehavior.Restrict);
    }
}
