using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class SlaTargetConfiguration : IEntityTypeConfiguration<SlaTarget>
{
    public void Configure(EntityTypeBuilder<SlaTarget> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("sla_target", t =>
        {
            t.HasCheckConstraint("CK_sla_target_priority", "[priority] IN ('low','medium','high','critical')");
        });
        b.HasKey(x => new { x.MunicipalityId, x.Priority });
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id").ValueGeneratedNever();
        b.Property(x => x.Priority).HasColumnName("priority").HasMaxLength(10).IsRequired().ValueGeneratedNever();
        b.Property(x => x.RespondHours).HasColumnName("respond_hours");
        b.Property(x => x.FixHours).HasColumnName("fix_hours");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_sla_target_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}
