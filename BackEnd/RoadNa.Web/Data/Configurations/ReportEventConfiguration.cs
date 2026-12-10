using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ReportEventConfiguration : IEntityTypeConfiguration<ReportEvent>
{
    public void Configure(EntityTypeBuilder<ReportEvent> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("report_event", t =>
        {
            t.HasCheckConstraint("CK_report_event_event_type", "[event_type] IN ('received','reviewed','assigned','in_progress','checking','closed','rejected','merged','withdrawn','reopened','edited')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.ReportId).HasColumnName("report_id");
        b.Property(x => x.ActorId).HasColumnName("actor_id");
        b.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(20).IsRequired();
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(300);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_report_event_report_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).HasConstraintName("FK_report_event_actor_id").OnDelete(DeleteBehavior.Restrict);
    }
}
