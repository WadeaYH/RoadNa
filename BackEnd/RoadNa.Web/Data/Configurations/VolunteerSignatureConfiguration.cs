using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VolunteerSignatureConfiguration : IEntityTypeConfiguration<VolunteerSignature>
{
    public void Configure(EntityTypeBuilder<VolunteerSignature> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("volunteer_signature", t =>
        {
            t.HasCheckConstraint("CK_signature_mark", "[signature_png] IS NOT NULL OR [typed_name] IS NOT NULL");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.PolicyId).HasColumnName("policy_id");
        b.Property(x => x.SignaturePng).HasColumnName("signature_png").HasColumnType("varbinary(max)");
        b.Property(x => x.TypedName).HasColumnName("typed_name").HasMaxLength(120);
        b.Property(x => x.SignedAt).HasColumnName("signed_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_volunteer_signature_user_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Policy).WithMany().HasForeignKey(x => x.PolicyId).HasConstraintName("FK_volunteer_signature_policy_id").OnDelete(DeleteBehavior.Restrict);
    }
}
