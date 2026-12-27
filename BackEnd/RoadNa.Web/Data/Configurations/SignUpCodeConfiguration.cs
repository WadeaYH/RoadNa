using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class SignUpCodeConfiguration : IEntityTypeConfiguration<SignUpCode>
{
    public void Configure(EntityTypeBuilder<SignUpCode> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("sign_up_code");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Email).HasColumnName("email").HasMaxLength(200).IsRequired();
        b.Property(x => x.CodeHash).HasColumnName("code_hash").HasMaxLength(64).IsRequired();
        b.Property(x => x.BrowserHash).HasColumnName("browser_hash").HasMaxLength(64).IsRequired();
        b.Property(x => x.SentAt).HasColumnName("sent_at").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.Tries).HasColumnName("tries").HasDefaultValue((byte)0);
        b.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
        b.Property(x => x.UsedAt).HasColumnName("used_at");
        b.HasIndex(x => new { x.Email, x.SentAt }).HasDatabaseName("IX_sign_up_code_email");
        b.HasIndex(x => x.SentAt).HasDatabaseName("IX_sign_up_code_sent_at");
    }
}
