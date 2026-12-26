using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VolunteerAdConfiguration : IEntityTypeConfiguration<VolunteerAd>
{
    public void Configure(EntityTypeBuilder<VolunteerAd> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("volunteer_ad", t =>
        {
            t.HasCheckConstraint("CK_volunteer_ad_kind", "[kind] IN ('work','resources')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(20).IsRequired();
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.PostedById).HasColumnName("posted_by_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(160).IsRequired();
        b.Property(x => x.Details).HasColumnName("details").HasMaxLength(600);
        b.Property(x => x.Place).HasColumnName("place").HasMaxLength(200).IsRequired();
        b.Property(x => x.StartsAt).HasColumnName("starts_at");
        b.Property(x => x.EndsAt).HasColumnName("ends_at");
        b.Property(x => x.Spots).HasColumnName("spots");
        b.Property(x => x.ReportId).HasColumnName("report_id");
        b.Property(x => x.ClosedAt).HasColumnName("closed_at");
        b.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(300);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UQ_volunteer_ad_code");
        b.HasIndex(x => new { x.ClosedAt, x.StartsAt }).HasDatabaseName("IX_volunteer_ad_open");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_volunteer_ad_municipality_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.PostedBy).WithMany().HasForeignKey(x => x.PostedById).HasConstraintName("FK_volunteer_ad_posted_by_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_volunteer_ad_report_id").OnDelete(DeleteBehavior.Restrict);
    }
}
