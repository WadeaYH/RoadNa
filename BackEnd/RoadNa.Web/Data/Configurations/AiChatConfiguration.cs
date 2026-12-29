using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

// Table and column names follow DataBase/database-data.js (snake_case).
public class AiChatConfiguration : IEntityTypeConfiguration<AiChat>
{
    public const int TitleLength = 120;

    public void Configure(EntityTypeBuilder<AiChat> b)
    {
        b.ToTable("ai_chat");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(TitleLength).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.LastMessageAt).HasColumnName("last_message_at");
        b.Property(x => x.DeletedAt).HasColumnName("deleted_at");
        b.HasIndex(x => new { x.UserId, x.MunicipalityId, x.LastMessageAt }).HasDatabaseName("IX_ai_chat_user_id_municipality_id_last_message_at");
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_ai_chat_user_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_ai_chat_municipality_id").OnDelete(DeleteBehavior.Restrict);
    }
}

public class AiChatMessageConfiguration : IEntityTypeConfiguration<AiChatMessage>
{
    public void Configure(EntityTypeBuilder<AiChatMessage> b)
    {
        b.ToTable("ai_chat_message", t =>
        {
            t.HasCheckConstraint("CK_ai_chat_message_state", "[state] IN ('writing','done','stopped','failed')");
            t.HasCheckConstraint("CK_ai_chat_message_role", "[role] IN ('reviewer','team_member','team_leader','supervisor','manager','admin')");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.ChatId).HasColumnName("chat_id");
        b.Property(x => x.Question).HasColumnName("question").HasMaxLength(500).IsRequired();
        b.Property(x => x.Answer).HasColumnName("answer").HasColumnType("nvarchar(max)");
        b.Property(x => x.State).HasColumnName("state").HasMaxLength(8).IsRequired();
        b.Property(x => x.Role).HasColumnName("role").HasMaxLength(20).IsRequired();
        b.Property(x => x.AskedAt).HasColumnName("asked_at");
        b.Property(x => x.AnsweredAt).HasColumnName("answered_at");
        b.HasIndex(x => x.ChatId).HasDatabaseName("IX_ai_chat_message_chat_id");
        // Deleting a chat takes its messages and their sources with it: nothing of a deleted chat stays behind.
        b.HasOne(x => x.Chat).WithMany(x => x.Messages).HasForeignKey(x => x.ChatId).HasConstraintName("FK_ai_chat_message_chat_id").OnDelete(DeleteBehavior.Cascade);
    }
}

public class AiChatSourceConfiguration : IEntityTypeConfiguration<AiChatSource>
{
    public void Configure(EntityTypeBuilder<AiChatSource> b)
    {
        b.ToTable("ai_chat_source");
        b.HasKey(x => new { x.MessageId, x.Number });
        b.Property(x => x.MessageId).HasColumnName("message_id").ValueGeneratedNever();
        b.Property(x => x.Number).HasColumnName("number").ValueGeneratedNever();
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.Section).HasColumnName("section").HasMaxLength(300);
        b.Property(x => x.Passage).HasColumnName("passage").HasMaxLength(2000).IsRequired();
        b.Property(x => x.DocumentId).HasColumnName("document_id");
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(260);
        b.Property(x => x.Card).HasColumnName("card").HasColumnType("nvarchar(max)");
        b.HasIndex(x => x.DocumentId).HasDatabaseName("IX_ai_chat_source_document_id");
        b.HasOne(x => x.Message).WithMany(x => x.Sources).HasForeignKey(x => x.MessageId).HasConstraintName("FK_ai_chat_source_message_id").OnDelete(DeleteBehavior.Cascade);
        // The super admin can still delete a document: the old answer keeps its name, but its text is not shown any more.
        b.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).HasConstraintName("FK_ai_chat_source_document_id").OnDelete(DeleteBehavior.SetNull);
    }
}
