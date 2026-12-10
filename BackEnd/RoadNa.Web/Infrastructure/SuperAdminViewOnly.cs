using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// Marks a controller or an action the super admin may still use to change things.
/// Today that is only account management; everything else inside a city is view only for the super admin.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowSuperAdminActionAttribute : Attribute;

/// <summary>
/// The "view only" rule of the super admin. The super admin belongs to no city and may look at every city,
/// but must not act inside one: no assigning, approving, publishing, posting, moving money or deciding.
/// Runs on every request, so a screen cannot forget it. Reading (GET) is always fine.
/// </summary>
public sealed class SuperAdminViewOnlyFilter(ICurrentUser user) : IAsyncActionFilter
{
    public const string Refusal = "The super admin can view every city and manage accounts, but cannot act inside a city. Sign in as that city's own staff to do this.";

    private static readonly string[] CityAreas = ["Admin", "Resident", "Team"];
    private static readonly string[] ReadingMethods = [HttpMethods.Get, HttpMethods.Head, HttpMethods.Options, HttpMethods.Trace];

    /// <summary>True when this person, area and method together are "a super admin acting inside a city".</summary>
    public static bool IsBlocked(string? role, string? area, string method, bool allowedAction) =>
        role == Statuses.AppUserRole.Admin
        && area is not null && CityAreas.Contains(area, StringComparer.OrdinalIgnoreCase)
        && !ReadingMethods.Contains(method, StringComparer.OrdinalIgnoreCase)
        && !allowedAction;

    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        context.RouteData.Values.TryGetValue("area", out var area);
        var allowed = context.ActionDescriptor.EndpointMetadata.OfType<AllowSuperAdminActionAttribute>().Any();

        if (!IsBlocked(user.Role, area as string, context.HttpContext.Request.Method, allowed)) return next();

        // The screens' scripts all read { ok, error } JSON.
        context.Result = new JsonResult(new { ok = false, error = Refusal }) { StatusCode = StatusCodes.Status403Forbidden };
        return Task.CompletedTask;
    }
}

public static class CurrentUserExtensions
{
    /// <summary>The super admin: role admin, no city. Views use this to hide the action buttons.</summary>
    public static bool IsSuperAdmin(this ICurrentUser user) => user.Role == Statuses.AppUserRole.Admin;
}
