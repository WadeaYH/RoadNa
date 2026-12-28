using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class TeamShiftConfiguration : IEntityTypeConfiguration<TeamShift>
{
    public void Configure(EntityTypeBuilder<TeamShift> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("team_shift", t =>
        {
            t.HasCheckConstraint("CK_team_shift_order", "[ends_at] > [starts_at]");
            t.HasCheckConstraint("CK_team_shift_kind", "[kind] IN ('day','evening','on_call','off')");
            t.HasCheckConstraint("CK_team_shift_times", "([kind] IN ('day','evening') AND [starts_at] IS NOT NULL AND [ends_at] IS NOT NULL) OR ([kind] IN ('on_call','off') AND [starts_at] IS NULL AND [ends_at] IS NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TeamId).HasColumnName("team_id");
        b.Property(x => x.Day).HasColumnName("day");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(8).IsRequired();
        b.Property(x => x.StartsAt).HasColumnName("starts_at");
        b.Property(x => x.EndsAt).HasColumnName("ends_at");
        b.Property(x => x.ChangedById).HasColumnName("changed_by_id");
        b.Property(x => x.ChangedAt).HasColumnName("changed_at");
        b.HasIndex(x => new { x.TeamId, x.Day }).IsUnique().HasDatabaseName("UX_team_shift_day");   // one plan for a crew and a day
        b.HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).HasConstraintName("FK_team_shift_team_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ChangedById).HasConstraintName("FK_team_shift_changed_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
