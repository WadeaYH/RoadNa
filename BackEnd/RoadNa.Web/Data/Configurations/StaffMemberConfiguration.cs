using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class StaffMemberConfiguration : IEntityTypeConfiguration<StaffMember>
{
    public void Configure(EntityTypeBuilder<StaffMember> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("staff_member");
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.Property(x => x.JobTitle).HasColumnName("job_title").HasMaxLength(80);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_staff_member_user_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).HasConstraintName("FK_staff_member_department_id").OnDelete(DeleteBehavior.Restrict);
    }
}
