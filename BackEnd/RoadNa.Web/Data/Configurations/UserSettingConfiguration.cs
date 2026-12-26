using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class UserSettingConfiguration : IEntityTypeConfiguration<UserSetting>
{
    public void Configure(EntityTypeBuilder<UserSetting> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("user_setting");
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        b.Property(x => x.ShowFirstName).HasColumnName("show_first_name").HasDefaultValue(true).HasSentinel(true);
        b.Property(x => x.AllowContact).HasColumnName("allow_contact").HasDefaultValue(true).HasSentinel(true);
        b.Property(x => x.NotifyEmail).HasColumnName("notify_email").HasDefaultValue(true).HasSentinel(true);
        b.Property(x => x.NotifyPush).HasColumnName("notify_push").HasDefaultValue(true).HasSentinel(true);
        b.Property(x => x.NotifySmsCritical).HasColumnName("notify_sms_critical").HasDefaultValue(false);
        b.Property(x => x.NotifyWeeklyDigest).HasColumnName("notify_weekly_digest").HasDefaultValue(false);
        b.Property(x => x.ForYou).HasColumnName("for_you").HasDefaultValue(true).HasSentinel(true);
        b.Property(x => x.EmailJobLateSince).HasColumnName("email_job_late_since");
        b.Property(x => x.EmailDecisionSince).HasColumnName("email_decision_since");
        b.Property(x => x.EmailSentBackSince).HasColumnName("email_sent_back_since");
        b.HasOne(x => x.User).WithOne().HasForeignKey<UserSetting>(x => x.UserId).HasConstraintName("FK_user_setting_user_id").OnDelete(DeleteBehavior.Restrict);
    }
}
