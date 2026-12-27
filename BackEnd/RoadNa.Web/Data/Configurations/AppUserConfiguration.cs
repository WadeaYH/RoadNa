using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("app_user", t =>
        {
            t.HasCheckConstraint("CK_app_user_role", "[role] IN ('resident','reviewer','team_member','team_leader','supervisor','manager','admin')");
            t.HasCheckConstraint("CK_app_user_city_found_by", "[city_found_by] IS NULL OR [city_found_by] IN ('location','hand')");
            t.HasCheckConstraint("CK_app_user_name_state", "[name_state] IS NULL OR [name_state] IN ('look','asked')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Email).HasColumnName("email").HasMaxLength(200).IsRequired();
        b.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(200);
        b.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(120).IsRequired();
        b.Property(x => x.PhoneNumber).HasColumnName("phone").HasMaxLength(30);
        b.Property(x => x.HomeAreaId).HasColumnName("home_area_id");
        b.Property(x => x.Role).HasColumnName("role").HasMaxLength(20).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true).HasSentinel(true);
        b.Property(x => x.VolunteerAvailable).HasColumnName("volunteer_available").HasDefaultValue(false);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.LastLoginAt).HasColumnName("last_login_at");
        // Written only by StaffRepository.MarkSeenAsync. Identity saves every column of a user it holds, so an older day could come back without this.
        b.Property(x => x.LastSeenOn).HasColumnName("last_seen_on").Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        b.Property(x => x.CityFoundBy).HasColumnName("city_found_by").HasMaxLength(10);
        b.Property(x => x.NameState).HasColumnName("name_state").HasMaxLength(10);
        b.Property(x => x.NameStateAt).HasColumnName("name_state_at");
        b.Property(x => x.PhotoKey).HasColumnName("photo_key").HasMaxLength(32);

        // The columns ASP.NET Identity keeps (login name, lock-out, stamps).
        b.Property(x => x.UserName).HasColumnName("user_name").HasMaxLength(256).IsRequired();
        b.Property(x => x.NormalizedUserName).HasColumnName("normalized_user_name").HasMaxLength(256).IsRequired();
        b.Property(x => x.NormalizedEmail).HasColumnName("normalized_email").HasMaxLength(200).IsRequired();
        b.Property(x => x.EmailConfirmed).HasColumnName("email_confirmed").HasDefaultValue(false);
        b.Property(x => x.SecurityStamp).HasColumnName("security_stamp").HasMaxLength(100);
        b.Property(x => x.ConcurrencyStamp).HasColumnName("concurrency_stamp").HasMaxLength(100).IsConcurrencyToken();
        b.Property(x => x.LockoutEnd).HasColumnName("lockout_end");
        b.Property(x => x.LockoutEnabled).HasColumnName("lockout_enabled").HasDefaultValue(true).HasSentinel(true);
        b.Property(x => x.AccessFailedCount).HasColumnName("access_failed_count").HasDefaultValue(0);
        // Not used by RoadNa (no SMS confirmation, no authenticator app), so they are not columns.
        b.Ignore(x => x.PhoneNumberConfirmed);
        b.Ignore(x => x.TwoFactorEnabled);

        b.HasIndex(x => x.Email).IsUnique().HasDatabaseName("UQ_app_user_email");
        b.HasIndex(x => x.NormalizedUserName).IsUnique().HasDatabaseName("UQ_app_user_normalized_user_name");
        b.HasIndex(x => x.NormalizedEmail).HasDatabaseName("IX_app_user_normalized_email");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_app_user_municipality_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.HomeArea).WithMany().HasForeignKey(x => x.HomeAreaId).HasConstraintName("FK_app_user_home_area_id").OnDelete(DeleteBehavior.Restrict);
    }
}
