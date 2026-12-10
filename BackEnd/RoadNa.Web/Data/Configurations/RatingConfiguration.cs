using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class RatingConfiguration : IEntityTypeConfiguration<Rating>
{
    public void Configure(EntityTypeBuilder<Rating> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("rating", t =>
        {
            t.HasCheckConstraint("CK_rating_stars", "[stars] BETWEEN 1 AND 5");
        });
        b.HasKey(x => x.ReportId);
        b.Property(x => x.ReportId).HasColumnName("report_id").ValueGeneratedNever();
        b.Property(x => x.Stars).HasColumnName("stars");
        b.Property(x => x.Comment).HasColumnName("comment").HasMaxLength(500);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_rating_report_id").OnDelete(DeleteBehavior.Restrict);
    }
}
