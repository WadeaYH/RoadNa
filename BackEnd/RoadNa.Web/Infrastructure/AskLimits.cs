using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// How often one visitor may ask a public question of the server. Counted in memory by the address of the connection, for one minute, and never written down.
/// Several phones can share one address (a mobile network), so the number is generous.
/// </summary>
public static class AskLimits
{
    public const string FindCity = "find-city";
    public const int FindCityPerMinute = 20;

    public static IServiceCollection AddAskLimits(this IServiceCollection services) => services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(FindCity, http => RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = FindCityPerMinute, Window = TimeSpan.FromMinutes(1) }));
        options.OnRejected = async (context, cancel) =>
            await context.HttpContext.Response.WriteAsJsonAsync(new { ok = false, error = "Too many tries. Wait a minute, or choose your city from the list." }, cancel);
    });
}
