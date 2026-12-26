using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class ProposalConfiguration : IEntityTypeConfiguration<Proposal>
{
    public void Configure(EntityTypeBuilder<Proposal> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("proposal");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.AreaId).HasColumnName("area_id");
        b.Property(x => x.CreatedById).HasColumnName("created_by_id");
        b.Property(x => x.Question).HasColumnName("question").HasMaxLength(200).IsRequired();
        b.Property(x => x.Details).HasColumnName("details").HasMaxLength(1000);
        b.Property(x => x.ClosesAt).HasColumnName("closes_at");
        b.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(300);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_proposal_municipality_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.AreaId).HasConstraintName("FK_proposal_area_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).HasConstraintName("FK_proposal_created_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
