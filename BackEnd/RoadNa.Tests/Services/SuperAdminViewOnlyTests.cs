using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Tests.Services;

/// <summary>The super admin works inside the chosen city on the admin screens, but only looks at the resident and crew screens.</summary>
public class SuperAdminViewOnlyTests
{
    [Theory]
    [InlineData("admin", "Admin", "POST", false, false)]     // acting as the city's manager (posting a volunteer ad, deciding): allowed
    [InlineData("admin", "Resident", "POST", false, true)]   // even a resident screen
    [InlineData("admin", "Team", "POST", false, true)]
    [InlineData("admin", "Admin", "GET", false, false)]      // looking is always fine
    [InlineData("admin", "Admin", "POST", true, false)]      // account management is allowed on purpose
    [InlineData("manager", "Admin", "POST", false, false)]   // a city manager is not touched by this rule
    [InlineData("admin", null, "POST", false, false)]        // sign-in and other pages outside the three areas
    public void Only_a_super_admin_changing_something_on_a_resident_or_crew_screen_is_blocked(string role, string? area, string method, bool allowed, bool blocked) =>
        Assert.Equal(blocked, SuperAdminViewOnlyFilter.IsBlocked(role, area, method, allowed));

    private static async Task<ActionExecutingContext> RunAsync(string? role, string method, bool allowedAction)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = method;
        var routes = new RouteData();
        routes.Values["area"] = "Team";
        var descriptor = new ActionDescriptor { EndpointMetadata = allowedAction ? [new AllowSuperAdminActionAttribute()] : [] };
        var context = new ActionExecutingContext(new ActionContext(http, routes, descriptor), [], new Dictionary<string, object?>(), new object());
        await new SuperAdminViewOnlyFilter(new FakeCurrentUser(null, role)).OnActionExecutionAsync(context, () => Task.FromResult<ActionExecutedContext>(null!));
        return context;
    }

    [Fact]
    public async Task The_filter_answers_a_clear_refusal_as_json()
    {
        var context = await RunAsync("admin", "POST", allowedAction: false);

        var result = Assert.IsType<JsonResult>(context.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        Assert.Equal(SuperAdminViewOnlyFilter.Refusal, result.Value!.GetType().GetProperty("error")!.GetValue(result.Value));
    }

    [Fact]
    public async Task The_filter_lets_everything_else_through()
    {
        Assert.Null((await RunAsync("admin", "GET", false)).Result);
        Assert.Null((await RunAsync("admin", "POST", true)).Result);
        Assert.Null((await RunAsync("manager", "POST", false)).Result);
        Assert.Null((await RunAsync("admin", "POST", true)).Result);
    }
}
