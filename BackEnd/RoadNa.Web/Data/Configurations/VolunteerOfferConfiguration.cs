using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VolunteerOfferConfiguration : IEntityTypeConfiguration<VolunteerOffer>
{
    public void Configure(EntityTypeBuilder<VolunteerOffer> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("volunteer_offer", t =>
        {
            t.HasCheckConstraint("CK_volunteer_offer_kind", "[kind] IN ('work','resources')");
            t.HasCheckConstraint("CK_volunteer_offer_status", "[status] IN ('checking','new','asked','accepted','declined','withdrawn')");
        });
        b.HasKey(x => x.Id);
        b.Ignore(x => x.FromCity);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
        b.Property(x => x.What).HasColumnName("what").HasMaxLength(400).IsRequired();
        b.Property(x => x.Availability).HasColumnName("availability").HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(10).IsRequired();
        b.Property(x => x.AdId).HasColumnName("ad_id");
        b.Property(x => x.ReportId).HasColumnName("report_id");
        b.Property(x => x.DeclineReason).HasColumnName("decline_reason").HasMaxLength(300);
        b.Property(x => x.DecidedById).HasColumnName("decided_by_id");
        b.Property(x => x.DecidedAt).HasColumnName("decided_at");
        b.Property(x => x.ReceivedAt).HasColumnName("received_at");
        b.Property(x => x.HoursGiven).HasColumnName("hours_given").HasColumnType("decimal(5,1)");
        b.Property(x => x.ItemsGiven).HasColumnName("items_given").HasMaxLength(300);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_volunteer_offer_user_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_volunteer_offer_municipality_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Ad).WithMany().HasForeignKey(x => x.AdId).HasConstraintName("FK_volunteer_offer_ad_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_volunteer_offer_report_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).HasConstraintName("FK_volunteer_offer_decided_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
