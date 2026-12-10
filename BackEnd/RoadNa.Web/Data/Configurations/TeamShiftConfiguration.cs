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
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TeamId).HasColumnName("team_id");
        b.Property(x => x.StartsAt).HasColumnName("starts_at");
        b.Property(x => x.EndsAt).HasColumnName("ends_at");
        b.HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).HasConstraintName("FK_team_shift_team_id").OnDelete(DeleteBehavior.Restrict);
    }
}
