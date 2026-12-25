using Microsoft.AspNetCore.Mvc.Filters;
using RoadNa.Web.Services.ForYou;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// Counts a staff page when its own person opens it, for "For you" on their dashboard. Only a real visit counts:
/// a search, a filter or the next page of a list on the same screen does not.
/// </summary>
public sealed class PageCountFilter(IActivityCounter counter) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) && context.HttpContext.User.Identity?.IsAuthenticated == true
            && request.Path.Value?.Trim('/').Split('/') is ["admin", var page] && request.Headers.Accept.ToString().Contains("text/html")
            && !request.Headers.ContainsKey("Sec-Purpose") && !CameFromTheSamePage(request))
            await counter.CountPageAsync(page.ToLowerInvariant());
        await next();
    }

    private static bool CameFromTheSamePage(HttpRequest request) =>
        Uri.TryCreate(request.Headers.Referer.ToString(), UriKind.Absolute, out var from) && from.AbsolutePath.TrimEnd('/').Equals(request.Path.Value!.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
}
