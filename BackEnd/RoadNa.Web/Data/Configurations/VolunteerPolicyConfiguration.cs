using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VolunteerPolicyConfiguration : IEntityTypeConfiguration<VolunteerPolicy>
{
    public void Configure(EntityTypeBuilder<VolunteerPolicy> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("volunteer_policy");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Version).HasColumnName("version");
        b.Property(x => x.Body).HasColumnName("body").HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Changes).HasColumnName("changes").HasMaxLength(400);
        b.Property(x => x.PublishedById).HasColumnName("published_by_id");
        b.Property(x => x.PublishedAt).HasColumnName("published_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.MunicipalityId, x.Version }).IsUnique().HasDatabaseName("UX_volunteer_policy_version");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_volunteer_policy_municipality_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.PublishedBy).WithMany().HasForeignKey(x => x.PublishedById).HasConstraintName("FK_volunteer_policy_published_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
