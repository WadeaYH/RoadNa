using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ProposalVoteConfiguration : IEntityTypeConfiguration<ProposalVote>
{
    public void Configure(EntityTypeBuilder<ProposalVote> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("proposal_vote", t => t.HasCheckConstraint("CK_proposal_vote_city_found_by", "[city_found_by] IS NULL OR [city_found_by] IN ('location','hand')"));
        b.HasKey(x => new { x.ProposalId, x.UserId });
        b.Property(x => x.ProposalId).HasColumnName("proposal_id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        b.Property(x => x.OptionId).HasColumnName("option_id");
        b.Property(x => x.VotedAt).HasColumnName("voted_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.ChangedAt).HasColumnName("changed_at");
        b.Property(x => x.CityFoundBy).HasColumnName("city_found_by").HasMaxLength(10);
        b.HasOne(x => x.Proposal).WithMany().HasForeignKey(x => x.ProposalId).HasConstraintName("FK_proposal_vote_proposal_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_proposal_vote_user_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Option).WithMany().HasForeignKey(x => x.OptionId).HasConstraintName("FK_proposal_vote_option_id").OnDelete(DeleteBehavior.Restrict);
    }
}
