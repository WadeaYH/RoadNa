using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// Marks a controller or an action the super admin may still use to change things.
/// Kept for the rare action in a resident or crew area the super admin may still use.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowSuperAdminActionAttribute : Attribute;

/// <summary>
/// The super admin belongs to no city; they work inside the city they choose (switcher in the sidebar) and act there as its manager
/// on the admin screens. The resident and crew screens belong to residents and crews, so the super admin only looks at them:
/// no reporting, voting, task steps. Runs on every request, so a screen cannot forget it. Reading (GET) is always fine.
/// </summary>
public sealed class SuperAdminViewOnlyFilter(ICurrentUser user) : IAsyncActionFilter
{
    public const string Refusal = "The super admin manages cities from the admin screens. Resident and crew actions belong to residents and crews.";

    private static readonly string[] CityAreas = ["Resident", "Team"];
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

    /// <summary>The number of the signed-in account, for a shared part of a page that has no model.</summary>
    public static int? IdOf(System.Security.Claims.ClaimsPrincipal person) => int.TryParse(person.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;
}
