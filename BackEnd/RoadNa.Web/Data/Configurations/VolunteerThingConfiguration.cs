using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VolunteerThingConfiguration : IEntityTypeConfiguration<VolunteerThing>
{
    public void Configure(EntityTypeBuilder<VolunteerThing> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("volunteer_thing", t =>
        {
            t.HasCheckConstraint("CK_volunteer_thing_type", "[type] IN ('vehicle','tools','materials','equipment','space','other')");
            t.HasCheckConstraint("CK_volunteer_thing_quantity", "[quantity] BETWEEN 1 AND 10000");
            t.HasCheckConstraint("CK_volunteer_thing_unit", "[unit] IN ('piece','set','box','bag','roll','sheet','kg','tonne','litre','metre','square_metre','cubic_metre')");
            t.HasCheckConstraint("CK_volunteer_thing_back", "([give] = 1 AND [back_by] IS NULL AND [returned_at] IS NULL) OR ([give] = 0 AND [back_by] IS NOT NULL)");
            t.HasCheckConstraint("CK_volunteer_thing_condition", "[condition] IN ('new','good','used')");
            t.HasCheckConstraint("CK_volunteer_thing_delivery", "[delivery] IN ('bring','collect')");
        });
        b.HasKey(x => x.OfferId);
        b.Property(x => x.OfferId).HasColumnName("offer_id").ValueGeneratedNever();
        b.Property(x => x.Type).HasColumnName("type").HasMaxLength(10).IsRequired();
        b.Property(x => x.Quantity).HasColumnName("quantity");
        b.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(12);
        b.Property(x => x.Give).HasColumnName("give");
        b.Property(x => x.BackBy).HasColumnName("back_by");
        b.Property(x => x.Condition).HasColumnName("condition").HasMaxLength(4);
        b.Property(x => x.Delivery).HasColumnName("delivery").HasMaxLength(7);
        b.Property(x => x.WithDriver).HasColumnName("with_driver");
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(300);
        b.Property(x => x.ReturnedAt).HasColumnName("returned_at");
        b.HasOne(x => x.Offer).WithOne(x => x.Thing).HasForeignKey<VolunteerThing>(x => x.OfferId).HasConstraintName("FK_volunteer_thing_offer_id").OnDelete(DeleteBehavior.Cascade);
    }
}

public class VolunteerThingPhotoConfiguration : IEntityTypeConfiguration<VolunteerThingPhoto>
{
    public void Configure(EntityTypeBuilder<VolunteerThingPhoto> b)
    {
        b.ToTable("volunteer_thing_photo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.OfferId).HasColumnName("offer_id");
        b.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(300).IsRequired();
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.HasIndex(x => x.OfferId).HasDatabaseName("IX_volunteer_thing_photo_offer_id");
        b.HasOne(x => x.Thing).WithMany(x => x.Photos).HasForeignKey(x => x.OfferId).HasConstraintName("FK_volunteer_thing_photo_offer_id").OnDelete(DeleteBehavior.Cascade);
    }
}
