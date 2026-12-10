using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("budget");
        b.HasKey(x => new { x.DepartmentId, x.Year });
        b.Property(x => x.DepartmentId).HasColumnName("department_id").ValueGeneratedNever();
        b.Property(x => x.Year).HasColumnName("year").ValueGeneratedNever();
        b.Property(x => x.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).HasConstraintName("FK_budget_department_id").OnDelete(DeleteBehavior.Restrict);
    }
}
