using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class MunicipalityConfiguration : IEntityTypeConfiguration<Municipality>
{
    public void Configure(EntityTypeBuilder<Municipality> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("municipality", t =>
        {
            t.HasCheckConstraint("CK_municipality_status", "[status] IN ('setup','live')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(4).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        b.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(120);
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(8).IsRequired();
        b.Property(x => x.Boundary).HasColumnName("boundary").HasColumnType("geography");
        b.Property(x => x.BorderSource).HasColumnName("border_source").HasMaxLength(200);
        b.Property(x => x.OpenedAt).HasColumnName("opened_at");
        b.Property(x => x.OpenedById).HasColumnName("opened_by");
        b.Property(x => x.VolunteerHourValue).HasColumnName("volunteer_hour_value").HasColumnType("decimal(6,2)").HasDefaultValue(0m);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UQ_municipality_code");
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.OpenedById).HasConstraintName("FK_municipality_opened_by").OnDelete(DeleteBehavior.Restrict);
    }
}
