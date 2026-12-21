using RoadNa.Web.Services.Auth;

namespace RoadNa.Tests;

/// <summary>A made-up signed-in person, so a test can say "as someone from city 3" without cookies or a web server.</summary>
public sealed class FakeCurrentUser(int? municipalityId = null, string? role = null, int? userId = null) : ICurrentUser
{
    public bool IsSignedIn => role is not null;
    public int? UserId => userId;
    public string? Role => role;
    public int? MunicipalityId => municipalityId;
}
