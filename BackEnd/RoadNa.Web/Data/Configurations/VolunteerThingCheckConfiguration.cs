using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class VolunteerThingCheckConfiguration : IEntityTypeConfiguration<VolunteerThingCheck>
{
    public void Configure(EntityTypeBuilder<VolunteerThingCheck> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("volunteer_thing_check", t =>
        {
            t.HasCheckConstraint("CK_volunteer_thing_check_result", "[result] IN ('approved','fix','question','refused','stopped')");
            t.HasCheckConstraint("CK_volunteer_thing_check_finished", "([finished_at] IS NULL AND [result] IS NULL) OR ([finished_at] IS NOT NULL AND [result] IS NOT NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.OfferId).HasColumnName("offer_id");
        b.Property(x => x.AskedAt).HasColumnName("asked_at");
        b.Property(x => x.Explanation).HasColumnName("explanation").HasMaxLength(300);
        b.Property(x => x.ChosenUnit).HasColumnName("chosen_unit").HasMaxLength(12);
        b.Property(x => x.Tries).HasColumnName("tries");
        b.Property(x => x.NextTryAt).HasColumnName("next_try_at");
        b.Property(x => x.FinishedAt).HasColumnName("finished_at");
        b.Property(x => x.Result).HasColumnName("result").HasMaxLength(8);
        b.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(12);
        b.Property(x => x.OtherUnit).HasColumnName("other_unit").HasMaxLength(12);
        b.Property(x => x.Shows).HasColumnName("shows").HasMaxLength(300);
        b.Property(x => x.Model).HasColumnName("model").HasMaxLength(60);
        b.HasIndex(x => x.OfferId).HasDatabaseName("IX_volunteer_thing_check_offer_id");
        b.HasIndex(x => x.AskedAt).HasDatabaseName("IX_volunteer_thing_check_waiting").HasFilter("[finished_at] IS NULL");
        b.HasOne(x => x.Thing).WithMany(x => x.Checks).HasForeignKey(x => x.OfferId).HasConstraintName("FK_volunteer_thing_check_offer_id").OnDelete(DeleteBehavior.Cascade);
    }
}

public class VolunteerThingProblemConfiguration : IEntityTypeConfiguration<VolunteerThingProblem>
{
    public void Configure(EntityTypeBuilder<VolunteerThingProblem> b)
    {
        b.ToTable("volunteer_thing_problem");
        b.HasKey(x => new { x.CheckId, x.Kind });
        b.Property(x => x.CheckId).HasColumnName("check_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(16);
        b.HasOne(x => x.Check).WithMany(x => x.Problems).HasForeignKey(x => x.CheckId).HasConstraintName("FK_volunteer_thing_problem_check_id").OnDelete(DeleteBehavior.Cascade);
    }
}
