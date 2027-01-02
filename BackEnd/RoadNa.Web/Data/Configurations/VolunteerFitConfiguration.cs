using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VolunteerFitConfiguration : IEntityTypeConfiguration<VolunteerFit>
{
    public void Configure(EntityTypeBuilder<VolunteerFit> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("volunteer_fit", t =>
        {
            t.HasCheckConstraint("CK_volunteer_fit_kind", "[kind] IN ('person','thing')");
            t.HasCheckConstraint("CK_volunteer_fit_answer", "[answer] IN ('helps','check','anyone','no')");
        });
        b.HasKey(x => new { x.AdId, x.Kind, x.Words });
        b.Property(x => x.AdId).HasColumnName("ad_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(6);
        // Compared letter by letter, the same as the code does.
        b.Property(x => x.Words).HasColumnName("words").HasMaxLength(400).UseCollation("Latin1_General_100_BIN2");
        b.Property(x => x.Answer).HasColumnName("answer").HasMaxLength(6).IsRequired();
        b.Property(x => x.Model).HasColumnName("model").HasMaxLength(60).IsRequired();
        b.Property(x => x.JudgedAt).HasColumnName("judged_at");
        b.HasOne(x => x.Ad).WithMany().HasForeignKey(x => x.AdId).HasConstraintName("FK_volunteer_fit_ad_id").OnDelete(DeleteBehavior.Cascade);
    }
}
