using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// The super admin belongs to no city, so they work inside one they choose (the switcher at the top of the sidebar).
/// This checks the choice on every request: it must be a live city, and when nothing valid was chosen the first live city is used.
/// Everyone else is untouched.
/// </summary>
public sealed class WorkingCityMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http, ApplicationDbContext db)
    {
        var isSuperAdmin = http.User.Identity?.IsAuthenticated == true
            && http.User.IsInRole(Statuses.AppUserRole.Admin)
            && !http.User.HasClaim(c => c.Type == AppClaims.Municipality);

        if (isSuperAdmin)
        {
            var live = await db.Municipalities.Where(m => m.Status == Statuses.MunicipalityLive).OrderBy(m => m.Id).Select(m => m.Id).ToListAsync();
            var chosen = int.TryParse(http.Request.Cookies[WorkingCity.CookieName], out var id) && live.Contains(id) ? id : live.FirstOrDefault();
            if (chosen != 0)
            {
                http.Items[WorkingCity.ItemKey] = chosen;
                if (http.Request.Cookies[WorkingCity.CookieName] != chosen.ToString())
                    http.Response.Cookies.Append(WorkingCity.CookieName, chosen.ToString(), CookieOptions(http));
            }
        }
        await next(http);
    }

    public static CookieOptions CookieOptions(HttpContext http) => new()
    {
        HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = http.Request.IsHttps, Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true,
    };
}
