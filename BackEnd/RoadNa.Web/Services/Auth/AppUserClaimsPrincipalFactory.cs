using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Services.Auth;

/// <summary>
/// Decides what goes into the sign-in cookie: who the person is, their role (one column on app_user),
/// their name and their city. Identity's own factory also reads claim and role tables RoadNa does not have.
/// </summary>
public sealed class AppUserClaimsPrincipalFactory(UserManager<AppUser> users, IOptions<IdentityOptions> options)
    : IUserClaimsPrincipalFactory<AppUser>
{
    public async Task<ClaimsPrincipal> CreateAsync(AppUser user)
    {
        var names = options.Value.ClaimsIdentity;
        var identity = new ClaimsIdentity(IdentityConstants.ApplicationScheme, names.UserNameClaimType, names.RoleClaimType);

        identity.AddClaim(new Claim(names.UserIdClaimType, user.Id.ToString()));
        identity.AddClaim(new Claim(names.UserNameClaimType, user.UserName ?? user.Email ?? ""));
        identity.AddClaim(new Claim(names.SecurityStampClaimType, await users.GetSecurityStampAsync(user) ?? ""));
        identity.AddClaim(new Claim(names.RoleClaimType, user.Role));
        identity.AddClaim(new Claim(AppClaims.FullName, user.FullName));
        if (user.MunicipalityId is int cityId)
            identity.AddClaim(new Claim(AppClaims.Municipality, cityId.ToString()));

        return new ClaimsPrincipal(identity);
    }
}
