using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ReopenRequestConfiguration : IEntityTypeConfiguration<ReopenRequest>
{
    public void Configure(EntityTypeBuilder<ReopenRequest> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("reopen_request");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.ReportId).HasColumnName("report_id");
        b.Property(x => x.RequestedById).HasColumnName("requested_by_id");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500).IsRequired();
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.WorkOrderId).IsUnique().HasDatabaseName("UQ_reopen_request_work_order_id");
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_reopen_request_report_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedById).HasConstraintName("FK_reopen_request_requested_by_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_reopen_request_work_order_id").OnDelete(DeleteBehavior.Restrict);
    }
}
