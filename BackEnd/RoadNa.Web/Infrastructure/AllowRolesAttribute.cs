using Microsoft.AspNetCore.Authorization;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// Puts a screen behind sign-in and lets only the listed roles open it. The super admin may always open it.
/// Use the names in <see cref="Statuses.AppUserRole"/>: <c>[AllowRoles(Statuses.AppUserRole.Manager)]</c>.
/// Someone signed in with another role is sent to their own first screen; someone not signed in, to Log in.
/// </summary>
public sealed class AllowRolesAttribute : AuthorizeAttribute
{
    public AllowRolesAttribute(params string[] roles) =>
        Roles = string.Join(",", roles.Append(Statuses.AppUserRole.Admin));
}
