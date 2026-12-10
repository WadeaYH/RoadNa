using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ReportFollowConfiguration : IEntityTypeConfiguration<ReportFollow>
{
    public void Configure(EntityTypeBuilder<ReportFollow> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("report_follow");
        b.HasKey(x => new { x.ReportId, x.UserId });
        b.Property(x => x.ReportId).HasColumnName("report_id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_report_follow_report_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_report_follow_user_id").OnDelete(DeleteBehavior.Restrict);
    }
}
