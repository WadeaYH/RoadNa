using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class AreaConfiguration : IEntityTypeConfiguration<Area>
{
    public void Configure(EntityTypeBuilder<Area> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("area");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
        b.Property(x => x.CenterLat).HasColumnName("center_lat").HasColumnType("decimal(9,6)");
        b.Property(x => x.CenterLng).HasColumnName("center_lng").HasColumnType("decimal(9,6)");
        b.HasIndex(x => new { x.MunicipalityId, x.Name }).IsUnique().HasDatabaseName("UX_area_name");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_area_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}
