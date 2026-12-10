using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class EscalationConfiguration : IEntityTypeConfiguration<Escalation>
{
    public void Configure(EntityTypeBuilder<Escalation> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("escalation");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.RaisedById).HasColumnName("raised_by_id");
        b.Property(x => x.SentToId).HasColumnName("sent_to_id");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500).IsRequired();
        b.Property(x => x.RaisedAt).HasColumnName("raised_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_escalation_work_order_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RaisedBy).WithMany().HasForeignKey(x => x.RaisedById).HasConstraintName("FK_escalation_raised_by_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.SentTo).WithMany().HasForeignKey(x => x.SentToId).HasConstraintName("FK_escalation_sent_to_id").OnDelete(DeleteBehavior.Restrict);
    }
}
