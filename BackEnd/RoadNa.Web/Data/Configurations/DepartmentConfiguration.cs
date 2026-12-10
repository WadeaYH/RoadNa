using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("department");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        b.HasIndex(x => new { x.MunicipalityId, x.Name }).IsUnique().HasDatabaseName("UX_department_name");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_department_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}
