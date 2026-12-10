using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("report", t =>
        {
            t.HasCheckConstraint("CK_report_priority", "[priority] IN ('low','medium','high','critical')");
            t.HasCheckConstraint("CK_report_stage", "[stage] IN ('review','waiting','assigned','in_progress','checking','closed','rejected','merged','withdrawn')");
            t.HasCheckConstraint("CK_report_source", "[source] IN ('resident','staff','proposal')");
            t.HasCheckConstraint("CK_report_ai_priority", "[ai_priority] IN ('low','medium','high','critical')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Reference).HasColumnName("reference").HasMaxLength(20).IsRequired();
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.ReporterId).HasColumnName("reporter_id");
        b.Property(x => x.CategoryId).HasColumnName("category_id");
        b.Property(x => x.AreaId).HasColumnName("area_id");
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasColumnName("description").HasMaxLength(2000).IsRequired();
        b.Property(x => x.Address).HasColumnName("address").HasMaxLength(200);
        b.Property(x => x.Lat).HasColumnName("lat").HasColumnType("decimal(9,6)");
        b.Property(x => x.Lng).HasColumnName("lng").HasColumnType("decimal(9,6)");
        b.Property(x => x.Priority).HasColumnName("priority").HasMaxLength(10).IsRequired();
        b.Property(x => x.Stage).HasColumnName("stage").HasMaxLength(12).IsRequired();
        b.Property(x => x.Source).HasColumnName("source").HasMaxLength(10).IsRequired();
        b.Property(x => x.AiPriority).HasColumnName("ai_priority").HasMaxLength(10);
        b.Property(x => x.AiSummary).HasColumnName("ai_summary").HasMaxLength(500);
        b.Property(x => x.DuplicateOfId).HasColumnName("duplicate_of_id");
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.Reference).IsUnique().HasDatabaseName("UQ_report_reference");
        b.HasIndex(x => new { x.MunicipalityId, x.Stage, x.CreatedAt }).HasDatabaseName("IX_report_stage");
        b.HasIndex(x => new { x.Lat, x.Lng }).HasDatabaseName("IX_report_location");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_report_municipality_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId).HasConstraintName("FK_report_reporter_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).HasConstraintName("FK_report_category_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.AreaId).HasConstraintName("FK_report_area_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.DuplicateOf).WithMany().HasForeignKey(x => x.DuplicateOfId).HasConstraintName("FK_report_duplicate_of_id").OnDelete(DeleteBehavior.Restrict);
    }
}
