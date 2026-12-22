using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VolunteerProfileConfiguration : IEntityTypeConfiguration<VolunteerProfile>
{
    public void Configure(EntityTypeBuilder<VolunteerProfile> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("volunteer_profile", t => t.HasCheckConstraint("CK_volunteer_profile_kind", "[can_work] = 1 OR [can_lend] = 1"));
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        b.Property(x => x.CanWork).HasColumnName("can_work");
        b.Property(x => x.CanLend).HasColumnName("can_lend");
        b.Property(x => x.Skills).HasColumnName("skills").HasMaxLength(400);
        b.Property(x => x.FreeDays).HasColumnName("free_days").HasMaxLength(40).IsRequired();
        b.Property(x => x.FreeTimes).HasColumnName("free_times").HasMaxLength(40).IsRequired();
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.User).WithOne().HasForeignKey<VolunteerProfile>(x => x.UserId).HasConstraintName("FK_volunteer_profile_user_id").OnDelete(DeleteBehavior.Restrict);
    }
}

public class VolunteerProfileCityConfiguration : IEntityTypeConfiguration<VolunteerProfileCity>
{
    public void Configure(EntityTypeBuilder<VolunteerProfileCity> b)
    {
        b.ToTable("volunteer_profile_municipality");
        b.HasKey(x => new { x.UserId, x.MunicipalityId });
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.HasIndex(x => x.MunicipalityId).HasDatabaseName("IX_volunteer_profile_municipality_municipality_id");
        b.HasOne(x => x.Profile).WithMany(x => x.Cities).HasForeignKey(x => x.UserId).HasConstraintName("FK_volunteer_profile_municipality_user_id").OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_volunteer_profile_municipality_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}
