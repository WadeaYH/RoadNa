using Microsoft.AspNetCore.Mvc.Filters;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Infrastructure;

/// <summary>Marks an address a page calls by itself with a POST. It does not count as the person being here.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ByItselfAttribute : Attribute;

/// <summary>
/// "Last seen" on Accounts: opening a page (or another part of a list) and doing something count. What a page asks for by itself
/// (the maps, new messages) does not: such a request does not ask for a page, or it is marked <see cref="ByItselfAttribute"/>.
/// </summary>
public sealed class LastSeenFilter(ILastSeen lastSeen) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated == true && IsThePerson(context.HttpContext.Request, context.ActionDescriptor.EndpointMetadata))
            await lastSeen.MarkAsync();
        await next();
    }

    public static bool IsThePerson(HttpRequest request, IEnumerable<object> metadata) =>
        HttpMethods.IsGet(request.Method)
            ? request.Headers.Accept.ToString().Contains("text/html") && !request.Headers.ContainsKey("Sec-Purpose")   // Sec-Purpose: the browser loads a page ahead
            : HttpMethods.IsPost(request.Method) && !metadata.OfType<ByItselfAttribute>().Any();
}
