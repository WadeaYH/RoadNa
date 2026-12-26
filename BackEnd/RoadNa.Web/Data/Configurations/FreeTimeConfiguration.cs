using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class FreeTimeConfiguration : IEntityTypeConfiguration<FreeTime>
{
    public void Configure(EntityTypeBuilder<FreeTime> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("free_time", t =>
        {
            t.HasCheckConstraint("CK_free_time_kind", "[kind] IN ('dates','period','repeat')");
            t.HasCheckConstraint("CK_free_time_owner", "([user_id] IS NULL AND [offer_id] IS NOT NULL) OR ([user_id] IS NOT NULL AND [offer_id] IS NULL)");
            t.HasCheckConstraint("CK_free_time_days", "([kind] = 'repeat' AND [weekdays] BETWEEN 1 AND 127 AND [every_weeks] IN (1,2)) OR ([kind] <> 'repeat' AND [weekdays] = 0 AND [every_weeks] = 1 AND [ends_on] IS NOT NULL)");
            t.HasCheckConstraint("CK_free_time_order", "[ends_on] IS NULL OR [ends_on] >= [starts_on]");
            t.HasCheckConstraint("CK_free_time_hours", "([from_minute] IS NULL AND [to_minute] IS NULL) OR ([from_minute] >= 0 AND [to_minute] > [from_minute] AND [to_minute] <= 1440)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.OfferId).HasColumnName("offer_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(6).IsRequired();
        b.Property(x => x.StartsOn).HasColumnName("starts_on");
        b.Property(x => x.EndsOn).HasColumnName("ends_on");
        b.Property(x => x.Weekdays).HasColumnName("weekdays");
        b.Property(x => x.EveryWeeks).HasColumnName("every_weeks");
        b.Property(x => x.FromMinute).HasColumnName("from_minute");
        b.Property(x => x.ToMinute).HasColumnName("to_minute");
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.UserId).HasDatabaseName("IX_free_time_user_id");
        b.HasIndex(x => x.OfferId).HasDatabaseName("IX_free_time_offer_id");
        b.HasOne(x => x.Profile).WithMany(x => x.FreeTimes).HasForeignKey(x => x.UserId).HasConstraintName("FK_free_time_user_id").OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Offer).WithMany(x => x.FreeTimes).HasForeignKey(x => x.OfferId).HasConstraintName("FK_free_time_offer_id").OnDelete(DeleteBehavior.Cascade);
    }
}

public class FreeTimeDateConfiguration : IEntityTypeConfiguration<FreeTimeDate>
{
    public void Configure(EntityTypeBuilder<FreeTimeDate> b)
    {
        b.ToTable("free_time_date");
        b.HasKey(x => new { x.FreeTimeId, x.Day });
        b.Property(x => x.FreeTimeId).HasColumnName("free_time_id");
        b.Property(x => x.Day).HasColumnName("day");
        b.HasOne(x => x.FreeTime).WithMany(x => x.Dates).HasForeignKey(x => x.FreeTimeId).HasConstraintName("FK_free_time_date_free_time_id").OnDelete(DeleteBehavior.Cascade);
    }
}
