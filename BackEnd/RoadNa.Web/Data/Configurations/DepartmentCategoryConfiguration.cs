using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class DepartmentCategoryConfiguration : IEntityTypeConfiguration<DepartmentCategory>
{
    public void Configure(EntityTypeBuilder<DepartmentCategory> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("department_category");
        b.HasKey(x => new { x.MunicipalityId, x.CategoryId });
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id").ValueGeneratedNever();
        b.Property(x => x.CategoryId).HasColumnName("category_id").ValueGeneratedNever();
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_department_category_municipality_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).HasConstraintName("FK_department_category_category_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).HasConstraintName("FK_department_category_department_id").OnDelete(DeleteBehavior.Restrict);
    }
}
