using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ProposalOptionConfiguration : IEntityTypeConfiguration<ProposalOption>
{
    public void Configure(EntityTypeBuilder<ProposalOption> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("proposal_option");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.ProposalId).HasColumnName("proposal_id");
        b.Property(x => x.Label).HasColumnName("label").HasMaxLength(100).IsRequired();
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.HasIndex(x => new { x.ProposalId, x.SortOrder }).IsUnique().HasDatabaseName("UX_proposal_option_order");
        b.HasOne(x => x.Proposal).WithMany().HasForeignKey(x => x.ProposalId).HasConstraintName("FK_proposal_option_proposal_id").OnDelete(DeleteBehavior.Restrict);
    }
}
