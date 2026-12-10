using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class EscalationDecisionConfiguration : IEntityTypeConfiguration<EscalationDecision>
{
    public void Configure(EntityTypeBuilder<EscalationDecision> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("escalation_decision", t =>
        {
            t.HasCheckConstraint("CK_escalation_decision_choice", "[choice] IN ('move_crew','call_help','overtime','extend','send_crew')");
        });
        b.HasKey(x => x.EscalationId);
        b.Property(x => x.EscalationId).HasColumnName("escalation_id").ValueGeneratedNever();
        b.Property(x => x.DecidedById).HasColumnName("decided_by_id");
        b.Property(x => x.Choice).HasColumnName("choice").HasMaxLength(12).IsRequired();
        b.Property(x => x.Message).HasColumnName("message").HasMaxLength(600).IsRequired();
        b.Property(x => x.DecidedAt).HasColumnName("decided_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasOne(x => x.Escalation).WithMany().HasForeignKey(x => x.EscalationId).HasConstraintName("FK_escalation_decision_escalation_id").OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).HasConstraintName("FK_escalation_decision_decided_by_id").OnDelete(DeleteBehavior.Restrict);
    }
}
