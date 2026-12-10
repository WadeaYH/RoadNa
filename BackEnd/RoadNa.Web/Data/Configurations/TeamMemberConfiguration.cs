using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    public void Configure(EntityTypeBuilder<TeamMember> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("team_member");
        b.HasKey(x => new { x.TeamId, x.UserId });
        b.Property(x => x.TeamId).HasColumnName("team_id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        b.HasIndex(x => x.UserId).IsUnique().HasDatabaseName("UQ_team_member_user_id");
        b.HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).HasConstraintName("FK_team_member_team_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_team_member_user_id").OnDelete(DeleteBehavior.Restrict);
    }
}
