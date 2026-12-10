using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class DepotConfiguration : IEntityTypeConfiguration<Depot>
{
    public void Configure(EntityTypeBuilder<Depot> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("depot");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        b.Property(x => x.Lat).HasColumnName("lat").HasColumnType("decimal(9,6)");
        b.Property(x => x.Lng).HasColumnName("lng").HasColumnType("decimal(9,6)");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_depot_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}
