using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class BudgetTransferConfiguration : IEntityTypeConfiguration<BudgetTransfer>
{
    public void Configure(EntityTypeBuilder<BudgetTransfer> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("budget_transfer", t =>
        {
            t.HasCheckConstraint("CK_budget_transfer", "[from_department_id] <> [to_department_id] AND [amount] > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.FromDepartmentId).HasColumnName("from_department_id");
        b.Property(x => x.ToDepartmentId).HasColumnName("to_department_id");
        b.Property(x => x.Year).HasColumnName("year");
        b.Property(x => x.Amount).HasColumnName("amount").HasColumnType("decimal(12,2)");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(300).IsRequired();
        b.Property(x => x.MovedById).HasColumnName("moved_by_id");
        b.Property(x => x.MovedAt).HasColumnName("moved_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.FromDepartment).WithMany().HasForeignKey(x => x.FromDepartmentId).HasConstraintName("FK_budget_transfer_from_department_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ToDepartment).WithMany().HasForeignKey(x => x.ToDepartmentId).HasConstraintName("FK_budget_transfer_to_department_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.MovedBy).WithMany().HasForeignKey(x => x.MovedById).HasConstraintName("FK_budget_transfer_moved_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
