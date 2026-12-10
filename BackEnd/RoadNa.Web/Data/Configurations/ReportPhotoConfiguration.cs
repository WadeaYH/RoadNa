using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ReportPhotoConfiguration : IEntityTypeConfiguration<ReportPhoto>
{
    public void Configure(EntityTypeBuilder<ReportPhoto> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("report_photo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.ReportId).HasColumnName("report_id");
        b.Property(x => x.Url).HasColumnName("url").HasMaxLength(300).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_report_photo_report_id").OnDelete(DeleteBehavior.Restrict);
    }
}
