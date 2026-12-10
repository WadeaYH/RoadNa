using System.Security.Claims;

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
    /// <summary>The user's city. Null for the super admin, who belongs to no city, and when nobody is signed in.</summary>
    int? MunicipalityId { get; }
}

/// <summary>The names of the extra claims RoadNa puts in the sign-in cookie.</summary>
public static class AppClaims
{
    public const string Municipality = "roadna:municipality";
    public const string FullName = "roadna:full_name";
}

/// <summary>Reads the signed-in person from the current web request.</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsSignedIn => Principal?.Identity?.IsAuthenticated == true;

    public int? UserId => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string? Role => Principal?.FindFirstValue(ClaimTypes.Role);

    public int? MunicipalityId => int.TryParse(Principal?.FindFirstValue(AppClaims.Municipality), out var id) ? id : null;
}
