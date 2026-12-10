using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class WorkNoteConfiguration : IEntityTypeConfiguration<WorkNote>
{
    public void Configure(EntityTypeBuilder<WorkNote> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("work_note");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.AuthorId).HasColumnName("author_id");
        b.Property(x => x.Body).HasColumnName("body").HasMaxLength(500).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_work_note_work_order_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).HasConstraintName("FK_work_note_author_id").OnDelete(DeleteBehavior.Restrict);
    }
}
