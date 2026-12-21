using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class AiDocumentConfiguration : IEntityTypeConfiguration<AiDocument>
{
    public void Configure(EntityTypeBuilder<AiDocument> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("ai_document", t =>
        {
            t.HasCheckConstraint("CK_ai_document_status", "[status] IN ('active','blocked')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.OriginalFileName).HasColumnName("original_file_name").HasMaxLength(260);
        b.Property(x => x.StoredFileName).HasColumnName("stored_file_name").HasMaxLength(64);
        b.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(100);
        b.Property(x => x.SizeBytes).HasColumnName("size_bytes").HasDefaultValue(0L);
        b.Property(x => x.ExtractedText).HasColumnName("extracted_text").HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(8).IsRequired().HasDefaultValue("active");
        b.Property(x => x.CreatedById).HasColumnName("created_by_id");
        b.Property(x => x.UpdatedById).HasColumnName("updated_by_id");
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.StoredFileName).IsUnique().HasDatabaseName("UQ_ai_document_stored_file_name");
        b.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).HasConstraintName("FK_ai_document_created_by_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.UpdatedBy).WithMany().HasForeignKey(x => x.UpdatedById).HasConstraintName("FK_ai_document_updated_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}

public class AiDocumentRoleConfiguration : IEntityTypeConfiguration<AiDocumentRole>
{
    public void Configure(EntityTypeBuilder<AiDocumentRole> b)
    {
        b.ToTable("ai_document_role", t =>
        {
            t.HasCheckConstraint("CK_ai_document_role_role", "[role] IN ('reviewer','team_member','team_leader','supervisor','manager','admin')");
        });
        b.HasKey(x => new { x.DocumentId, x.Role });
        b.Property(x => x.DocumentId).HasColumnName("document_id").ValueGeneratedNever();
        b.Property(x => x.Role).HasColumnName("role").HasMaxLength(20).IsRequired();
        b.HasOne(x => x.Document).WithMany(x => x.Roles).HasForeignKey(x => x.DocumentId).HasConstraintName("FK_ai_document_role_document_id").OnDelete(DeleteBehavior.Restrict);
    }
}

public class AiDocumentCityConfiguration : IEntityTypeConfiguration<AiDocumentCity>
{
    public void Configure(EntityTypeBuilder<AiDocumentCity> b)
    {
        b.ToTable("ai_document_municipality");
        b.HasKey(x => new { x.DocumentId, x.MunicipalityId });
        b.Property(x => x.DocumentId).HasColumnName("document_id").ValueGeneratedNever();
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id").ValueGeneratedNever();
        b.HasIndex(x => x.MunicipalityId).HasDatabaseName("IX_ai_document_municipality_municipality_id");
        b.HasOne(x => x.Document).WithMany(x => x.Cities).HasForeignKey(x => x.DocumentId).HasConstraintName("FK_ai_document_municipality_document_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_ai_document_municipality_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}
