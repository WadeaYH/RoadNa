using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace RoadNa.Web.Services.Auth;

/// <summary>
/// What the server remembers about a sign up between its steps, in two cookies the page's scripts cannot read: the random word that ties an email code to this browser,
/// and the cities found by location (sealed, so nobody can write one in). Never the place itself. Both end after an hour, or when the account is made.
/// </summary>
public interface ISignUpMemory
{
    string? Browser { get; set; }
    IReadOnlyCollection<int> FoundCities { get; set; }
    void Forget();
}

public sealed class SignUpMemory(IHttpContextAccessor accessor, IDataProtectionProvider protection) : ISignUpMemory
{
    private const string BrowserCookie = "roadna_signup", CityCookie = "roadna_signup_city";
    private static readonly TimeSpan Life = TimeSpan.FromMinutes(75);   // a code is confirmed within 10 minutes and then counts for an hour

    private readonly ITimeLimitedDataProtector seal = protection.CreateProtector("RoadNa.SignUp.FoundCities").ToTimeLimitedDataProtector();
    private HttpContext Http => accessor.HttpContext!;

    public string? Browser
    {
        get => Http.Request.Cookies[BrowserCookie];
        set => Http.Response.Cookies.Append(BrowserCookie, value ?? "", Options());
    }

    public IReadOnlyCollection<int> FoundCities
    {
        get
        {
            if (Http.Request.Cookies[CityCookie] is not { Length: > 0 } sealedText) return [];
            try { return [.. seal.Unprotect(sealedText).Split(',').Select(int.Parse)]; }
            catch (Exception ex) when (ex is CryptographicException or FormatException) { return []; }
        }
        set
        {
            if (value.Count == 0) Http.Response.Cookies.Delete(CityCookie, Options());
            else Http.Response.Cookies.Append(CityCookie, seal.Protect(string.Join(',', value), TimeSpan.FromHours(1)), Options());
        }
    }

    public void Forget()
    {
        Http.Response.Cookies.Delete(BrowserCookie, Options());
        Http.Response.Cookies.Delete(CityCookie, Options());
    }

    private CookieOptions Options() => new() { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = Http.Request.IsHttps, Path = "/account", MaxAge = Life, IsEssential = true };
}
