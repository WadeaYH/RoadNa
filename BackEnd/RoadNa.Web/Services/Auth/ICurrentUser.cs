using System.Security.Claims;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Auth;

/// <summary>
/// Who is making this request. The rest of the code asks this instead of reading cookies or claims itself,
/// so a service can be tested with a made-up user.
/// </summary>
public interface ICurrentUser
{
    bool IsSignedIn { get; }
    int? UserId { get; }
    string? Role { get; }
    /// <summary>
    /// The city this request works in. Staff and residents: their own city. The super admin belongs to no city, so it is the city
    /// they chose to work in (see <see cref="WorkingCity"/>), except on platform-wide screens ([AllCities]) where it is null = every city.
    /// Null when nobody is signed in.
    /// </summary>
    int? MunicipalityId { get; }

    /// <summary>The city this person works in, even on a platform-wide screen where <see cref="MunicipalityId"/> is null (the sidebar switcher shows it).</summary>
    int? WorkingCityId => MunicipalityId;

    /// <summary>The signed-in resident, or null for a guest and for staff. Public pages use it to show a person their own votes and reports.</summary>
    int? ResidentId => Role == Statuses.AppUserRole.Resident ? UserId : null;
}

/// <summary>The names of the extra claims RoadNa puts in the sign-in cookie.</summary>
public static class AppClaims
{
    public const string Municipality = "roadna:municipality";
    public const string FullName = "roadna:full_name";
}

/// <summary>Marks a platform-wide screen (accounts, municipalities): the super admin sees every city there, not just the working one.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllCitiesAttribute : Attribute;

/// <summary>Where the super admin's chosen city is kept: a cookie, and the request's Items once the middleware has checked it.</summary>
public static class WorkingCity
{
    public const string CookieName = "roadna_city";
    public const string ItemKey = "roadna:working-city";
}

/// <summary>The city a background job works in (one per scope). Only used when there is no web request, so it can never change what a person sees.</summary>
public sealed class ActingCity
{
    public int? Id { get; set; }
}

/// <summary>Reads the signed-in person from the current web request (or the city of the background job).</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor, ActingCity acting) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsSignedIn => Principal?.Identity?.IsAuthenticated == true;

    public int? UserId => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string? Role => Principal?.FindFirstValue(ClaimTypes.Role);

    private bool HasOwnCity => int.TryParse(Principal?.FindFirstValue(AppClaims.Municipality), out _);

    public int? WorkingCityId
    {
        get
        {
            if (accessor.HttpContext is null) return acting.Id;
            if (int.TryParse(Principal?.FindFirstValue(AppClaims.Municipality), out var own)) return own;
            if (Role != Statuses.AppUserRole.Admin || accessor.HttpContext is not { } http) return null;
            if (http.Items[WorkingCity.ItemKey] is int checkedCity) return checkedCity;
            return int.TryParse(http.Request.Cookies[WorkingCity.CookieName], out var chosen) ? chosen : null;
        }
    }

    public int? MunicipalityId =>
        !HasOwnCity && accessor.HttpContext?.GetEndpoint()?.Metadata.GetMetadata<AllCitiesAttribute>() is not null ? null : WorkingCityId;
}
