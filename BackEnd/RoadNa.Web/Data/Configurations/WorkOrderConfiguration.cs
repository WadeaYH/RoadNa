using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class WorkOrderConfiguration : IEntityTypeConfiguration<WorkOrder>
{
    public void Configure(EntityTypeBuilder<WorkOrder> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("work_order", t =>
        {
            t.HasCheckConstraint("CK_work_order_status", "[status] IN ('assigned','on_way','arrived','in_progress','checking','sent_back','returned','approved')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(20).IsRequired();
        b.Property(x => x.ReportId).HasColumnName("report_id");
        b.Property(x => x.TeamId).HasColumnName("team_id");
        b.Property(x => x.AssignedById).HasColumnName("assigned_by_id");
        b.Property(x => x.ReworkOfId).HasColumnName("rework_of_id");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(12).IsRequired();
        b.Property(x => x.QueuePosition).HasColumnName("queue_position").HasDefaultValue((short)0);
        b.Property(x => x.DueAt).HasColumnName("due_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.LateToldAt).HasColumnName("late_told_at");
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UQ_work_order_code");
        b.HasIndex(x => x.ReportId).IsUnique().HasFilter("[status] IN ('assigned','on_way','arrived','in_progress','checking','sent_back')").HasDatabaseName("UX_work_order_one_open");
        b.HasIndex(x => new { x.TeamId, x.Status, x.QueuePosition }).HasDatabaseName("IX_work_order_queue");
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_work_order_report_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).HasConstraintName("FK_work_order_team_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AssignedBy).WithMany().HasForeignKey(x => x.AssignedById).HasConstraintName("FK_work_order_assigned_by_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ReworkOf).WithMany().HasForeignKey(x => x.ReworkOfId).HasConstraintName("FK_work_order_rework_of_id").OnDelete(DeleteBehavior.Restrict);
    }
}
