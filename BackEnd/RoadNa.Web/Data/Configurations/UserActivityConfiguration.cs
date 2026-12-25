using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

// Table and column names follow DataBase/database-data.js (snake_case).
public class UserActivityConfiguration : IEntityTypeConfiguration<UserActivity>
{
    public void Configure(EntityTypeBuilder<UserActivity> b)
    {
        b.ToTable("user_activity", t =>
        {
            t.HasCheckConstraint("CK_user_activity_kind", "[kind] IN ('page','subject')");
            t.HasCheckConstraint("CK_user_activity_role", "[role] IN ('reviewer','team_member','team_leader','supervisor','manager','admin')");
        });
        b.HasKey(x => new { x.UserId, x.MunicipalityId, x.Role, x.WeekStart, x.Kind, x.Name });
        b.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id").ValueGeneratedNever();
        b.Property(x => x.Role).HasColumnName("role").HasMaxLength(20).IsRequired();
        b.Property(x => x.WeekStart).HasColumnName("week_start");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(8).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(40).IsRequired();
        b.Property(x => x.Times).HasColumnName("times");
        b.HasIndex(x => x.MunicipalityId).HasDatabaseName("IX_user_activity_municipality_id");
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_user_activity_user_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_user_activity_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}

public class ForYouCardConfiguration : IEntityTypeConfiguration<ForYouCard>
{
    public void Configure(EntityTypeBuilder<ForYouCard> b)
    {
        b.ToTable("for_you_card", t => t.HasCheckConstraint("CK_for_you_card_choice", "[choice] IN ('always','never')"));
        b.HasKey(x => new { x.UserId, x.MunicipalityId, x.Card });
        b.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id").ValueGeneratedNever();
        b.Property(x => x.Card).HasColumnName("card").HasMaxLength(40).IsRequired();
        b.Property(x => x.Choice).HasColumnName("choice").HasMaxLength(6);
        b.Property(x => x.Place).HasColumnName("place");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(120);
        b.Property(x => x.Sentence).HasColumnName("sentence").HasMaxLength(200);
        b.Property(x => x.ChosenAt).HasColumnName("chosen_at");
        b.HasIndex(x => x.MunicipalityId).HasDatabaseName("IX_for_you_card_municipality_id");
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_for_you_card_user_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_for_you_card_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}
