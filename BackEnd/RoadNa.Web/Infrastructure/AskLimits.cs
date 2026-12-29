using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// How often one visitor may ask a public question of the server. Counted in memory by the visitor's address (behind a tunnel the one it reports, see Tunnel), and never written down.
/// Several phones can share one address (a mobile network), so the numbers are generous. An email has its own, stricter limit (SignUpCodeService).
/// </summary>
public static class AskLimits
{
    public const string FindCity = "find-city", SendCode = "send-code", CheckCode = "check-code", CheckName = "check-name", Letter = "letter";
    public const int FindCityPerMinute = 20;

    private static readonly Dictionary<string, (int Times, TimeSpan In, string Error)> Limits = new()
    {
        [FindCity] = (FindCityPerMinute, TimeSpan.FromMinutes(1), "Too many tries. Wait a minute, or choose your city from the list."),
        [SendCode] = (20, TimeSpan.FromMinutes(10), "Too many codes from here. Wait ten minutes, then try again."),
        [CheckCode] = (40, TimeSpan.FromMinutes(10), "Too many tries from here. Wait ten minutes, then try again."),
        [Letter] = (30, TimeSpan.FromMinutes(10), "Too many tries from here. Your text is still here. Wait ten minutes, then try again."),   // tries; the letters themselves: LetterLimits
        [CheckName] = (15, TimeSpan.FromMinutes(1), "Too many tries. Wait a minute."),
    };

    public static IServiceCollection AddAskLimits(this IServiceCollection services) => services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        foreach (var (name, limit) in Limits)
            options.AddPolicy(name, http => RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = limit.Times, Window = limit.In }));
        options.OnRejected = async (context, cancel) =>
        {
            var name = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName ?? "";
            await context.HttpContext.Response.WriteAsJsonAsync(new { ok = false, error = Limits.TryGetValue(name, out var limit) ? limit.Error : "Too many tries. Wait a minute." }, cancel);
        };
    });
}
