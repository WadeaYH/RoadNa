using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class AiCardConfiguration : IEntityTypeConfiguration<AiCard>
{
    public void Configure(EntityTypeBuilder<AiCard> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("ai_card", t =>
        {
            t.HasCheckConstraint("CK_ai_card_kind", "[kind] IN ('report','repair','crew')");
            t.HasCheckConstraint("CK_ai_card_about", "[report_id] IS NOT NULL OR [team_id] IS NOT NULL");
            t.HasCheckConstraint("CK_ai_card_result", "[result] IN ('done','failed','stopped')");
            t.HasCheckConstraint("CK_ai_card_finished", "([finished_at] IS NULL AND [result] IS NULL) OR ([finished_at] IS NOT NULL AND [result] IS NOT NULL)");
            t.HasCheckConstraint("CK_ai_card_priority", "[priority] IN ('low','medium','high','critical')");
            t.HasCheckConstraint("CK_ai_card_advice", "[advice] IN ('accept','photo','look','send_back')");
            t.HasCheckConstraint("CK_ai_card_confidence", "[confidence] <= 100");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(8).IsRequired();
        b.Property(x => x.ReportId).HasColumnName("report_id");
        b.Property(x => x.TeamId).HasColumnName("team_id");
        b.Property(x => x.PhotoIds).HasColumnName("photo_ids").HasMaxLength(60);
        b.Property(x => x.AskedAt).HasColumnName("asked_at");
        b.Property(x => x.Tries).HasColumnName("tries");
        b.Property(x => x.NextTryAt).HasColumnName("next_try_at");
        b.Property(x => x.FinishedAt).HasColumnName("finished_at");
        b.Property(x => x.Result).HasColumnName("result").HasMaxLength(8);
        b.Property(x => x.Shows).HasColumnName("shows").HasMaxLength(600);
        b.Property(x => x.PhotoMatch).HasColumnName("photo_match").HasMaxLength(12);
        b.Property(x => x.WordsClear).HasColumnName("words_clear").HasMaxLength(12);
        b.Property(x => x.PhotoQuality).HasColumnName("photo_quality").HasMaxLength(12);
        b.Property(x => x.Danger).HasColumnName("danger").HasMaxLength(12);
        b.Property(x => x.CategoryId).HasColumnName("category_id");
        b.Property(x => x.Priority).HasColumnName("priority").HasMaxLength(10);
        b.Property(x => x.Advice).HasColumnName("advice").HasMaxLength(10);
        b.Property(x => x.Explanation).HasColumnName("explanation").HasMaxLength(600);
        b.Property(x => x.Confidence).HasColumnName("confidence");
        b.Property(x => x.Model).HasColumnName("model").HasMaxLength(60);
        b.Property(x => x.Outside).HasColumnName("outside");
        b.HasIndex(x => new { x.ReportId, x.Kind }).HasDatabaseName("IX_ai_card_report_id");
        b.HasIndex(x => x.TeamId).HasDatabaseName("IX_ai_card_team_id");
        b.HasIndex(x => x.AskedAt).HasDatabaseName("IX_ai_card_waiting").HasFilter("[finished_at] IS NULL");
        b.HasOne(x => x.Municipality).WithMany().HasForeignKey(x => x.MunicipalityId).HasConstraintName("FK_ai_card_municipality_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).HasConstraintName("FK_ai_card_report_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).HasConstraintName("FK_ai_card_team_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).HasConstraintName("FK_ai_card_category_id").OnDelete(DeleteBehavior.Restrict);
    }
}
