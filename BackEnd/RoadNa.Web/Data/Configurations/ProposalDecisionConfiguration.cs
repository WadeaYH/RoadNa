using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ProposalDecisionConfiguration : IEntityTypeConfiguration<ProposalDecision>
{
    public void Configure(EntityTypeBuilder<ProposalDecision> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("proposal_decision", t =>
        {
            t.HasCheckConstraint("CK_proposal_decision_choice", "[choice] IN ('go_ahead','not_now','change_plan')");
        });
        b.HasKey(x => x.ProposalId);
        b.Property(x => x.ProposalId).HasColumnName("proposal_id").ValueGeneratedNever();
        b.Property(x => x.DecidedById).HasColumnName("decided_by_id");
        b.Property(x => x.Choice).HasColumnName("choice").HasMaxLength(12).IsRequired();
        b.Property(x => x.Message).HasColumnName("message").HasMaxLength(600).IsRequired();
        b.Property(x => x.DecidedAt).HasColumnName("decided_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.Proposal).WithMany().HasForeignKey(x => x.ProposalId).HasConstraintName("FK_proposal_decision_proposal_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).HasConstraintName("FK_proposal_decision_decided_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
