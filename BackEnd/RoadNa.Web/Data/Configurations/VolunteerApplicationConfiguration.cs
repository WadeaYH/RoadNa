using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VolunteerApplicationConfiguration : IEntityTypeConfiguration<VolunteerApplication>
{
    public void Configure(EntityTypeBuilder<VolunteerApplication> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("volunteer_application", t =>
        {
            t.HasCheckConstraint("CK_volunteer_application_status", "[status] IN ('pending','invited','accepted','declined','withdrawn','ended')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.AdId).HasColumnName("ad_id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(300);
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(10).IsRequired();
        b.Property(x => x.DecidedById).HasColumnName("decided_by_id");
        b.Property(x => x.DecidedAt).HasColumnName("decided_at");
        b.Property(x => x.HoursGiven).HasColumnName("hours_given").HasColumnType("decimal(5,1)");
        b.Property(x => x.ItemsGiven).HasColumnName("items_given").HasMaxLength(300);
        b.Property(x => x.InvitedTimes).HasColumnName("invited_times").HasDefaultValue((byte)0);
        b.Ignore(x => x.SaidNo);
        b.Property(x => x.AppliedAt).HasColumnName("applied_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.AdId, x.UserId }).IsUnique().HasDatabaseName("UX_volunteer_application_once");
        b.HasOne(x => x.Ad).WithMany().HasForeignKey(x => x.AdId).HasConstraintName("FK_volunteer_application_ad_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_volunteer_application_user_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).HasConstraintName("FK_volunteer_application_decided_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
