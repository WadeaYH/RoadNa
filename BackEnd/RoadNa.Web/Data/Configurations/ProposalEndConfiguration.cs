using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ProposalEndConfiguration : IEntityTypeConfiguration<ProposalEnd>
{
    public void Configure(EntityTypeBuilder<ProposalEnd> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("proposal_end", t => t.HasCheckConstraint("CK_proposal_end_kind", "[kind] IN ('early','cancelled')"));
        b.HasKey(x => x.ProposalId);
        b.Property(x => x.ProposalId).HasColumnName("proposal_id").ValueGeneratedNever();
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(600).IsRequired();
        b.Property(x => x.EndedById).HasColumnName("ended_by_id");
        b.Property(x => x.EndedAt).HasColumnName("ended_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.FirstClosesAt).HasColumnName("first_closes_at");
        b.HasOne(x => x.Proposal).WithMany().HasForeignKey(x => x.ProposalId).HasConstraintName("FK_proposal_end_proposal_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.EndedBy).WithMany().HasForeignKey(x => x.EndedById).HasConstraintName("FK_proposal_end_ended_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
