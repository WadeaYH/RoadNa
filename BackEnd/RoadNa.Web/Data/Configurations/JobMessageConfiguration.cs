using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class JobMessageConfiguration : IEntityTypeConfiguration<JobMessage>
{
    public void Configure(EntityTypeBuilder<JobMessage> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("job_message", t => t.HasCheckConstraint("CK_job_message_body", "[body] <> '' OR [photo_url] IS NOT NULL OR [photo_removed_at] IS NOT NULL"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.AuthorId).HasColumnName("author_id");
        b.Property(x => x.Body).HasColumnName("body").HasMaxLength(500).IsRequired();
        b.Property(x => x.PhotoUrl).HasColumnName("photo_url").HasMaxLength(300);
        b.Property(x => x.PhotoRemovedAt).HasColumnName("photo_removed_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.WorkOrderId).HasDatabaseName("IX_job_message_work_order_id");
        b.HasIndex(x => x.AuthorId).HasDatabaseName("IX_job_message_author_id");
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_job_message_work_order_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).HasConstraintName("FK_job_message_author_id").OnDelete(DeleteBehavior.Restrict);
    }
}

public class JobMessageReadConfiguration : IEntityTypeConfiguration<JobMessageRead>
{
    public void Configure(EntityTypeBuilder<JobMessageRead> b)
    {
        b.ToTable("job_message_read");
        b.HasKey(x => new { x.WorkOrderId, x.UserId });
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id").ValueGeneratedNever();
        b.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        b.Property(x => x.LastMessageId).HasColumnName("last_message_id");
        b.HasIndex(x => x.UserId).HasDatabaseName("IX_job_message_read_user_id");
        b.HasIndex(x => x.LastMessageId).HasDatabaseName("IX_job_message_read_last_message_id");
        b.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).HasConstraintName("FK_job_message_read_work_order_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_job_message_read_user_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.LastMessage).WithMany().HasForeignKey(x => x.LastMessageId).HasConstraintName("FK_job_message_read_last_message_id").OnDelete(DeleteBehavior.Restrict);
    }
}
