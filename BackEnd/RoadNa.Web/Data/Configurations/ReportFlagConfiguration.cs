using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ReportFlagConfiguration : IEntityTypeConfiguration<ReportFlag>
{
    public void Configure(EntityTypeBuilder<ReportFlag> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("report_flag", t =>
        {
            t.HasCheckConstraint("CK_report_flag_flag", "[flag] IN ('traffic','pedestrians','school','night')");
        });
        b.HasKey(x => new { x.ReportId, x.Flag });
        b.Property(x => x.ReportId).HasColumnName("report_id").ValueGeneratedNever();
        b.Property(x => x.Flag).HasColumnName("flag").HasMaxLength(12).IsRequired();
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_report_flag_report_id").OnDelete(DeleteBehavior.Restrict);
    }
}
