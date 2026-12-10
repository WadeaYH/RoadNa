using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

/// <summary>
/// The passkeys (Face ID, fingerprint, Windows Hello). The class comes from ASP.NET Identity; here it gets
/// RoadNa's table and column names. The credential id is the key, so one passkey can belong to only one account.
/// Mirrors the <c>user_passkey</c> table in DataBase/database-data.js.
/// </summary>
public class UserPasskeyConfiguration : IEntityTypeConfiguration<IdentityUserPasskey<int>>
{
    public void Configure(EntityTypeBuilder<IdentityUserPasskey<int>> b)
    {
        b.ToTable("user_passkey");
        b.HasKey(x => x.CredentialId);
        b.Property(x => x.CredentialId).HasColumnName("credential_id").HasMaxLength(1024);
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.OwnsOne(x => x.Data).ToJson("data");
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).HasConstraintName("FK_user_passkey_user_id").OnDelete(DeleteBehavior.Restrict);
    }
}
