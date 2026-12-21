using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class AiBriefingConfiguration : IEntityTypeConfiguration<AiBriefing>
{
    public void Configure(EntityTypeBuilder<AiBriefing> b)
    {
        b.ToTable("ai_briefing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Content).HasColumnName("content").HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ByModel).HasColumnName("by_model");
        b.Property(x => x.Model).HasColumnName("model").HasMaxLength(100);
        b.Property(x => x.GeneratedAt).HasColumnName("generated_at");
        b.HasIndex(x => new { x.MunicipalityId, x.GeneratedAt }).HasDatabaseName("IX_ai_briefing_municipality_id_generated_at");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_ai_briefing_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}
