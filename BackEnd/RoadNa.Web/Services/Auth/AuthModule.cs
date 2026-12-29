using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Auth;

/// <summary>Sets up ASP.NET Identity (accounts, passwords, passkeys, the sign-in cookie) and the auth services.</summary>
public sealed class AuthModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ActingCity>();
        services.AddScoped<ICurrentUser, CurrentUser>();

        // Accounts live in app_user. No role tables: the role is one column, put in the cookie by AppUserClaimsPrincipalFactory.
        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // The same four rules the "new password" screen shows.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                // Five wrong passwords lock the account for 15 minutes.
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddTokenProvider<FirstLinkTokenProvider>(FirstLinkTokenProvider.Provider);   // the first link of new staff, which works longer

        // The reset link (the "check your email" screen says 30 minutes).
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = LinkTimes.Reset);
        services.AddScoped<IUserClaimsPrincipalFactory<AppUser>, AppUserClaimsPrincipalFactory>();
        // How often an open session is checked against the account. A turned-off account or an old password ends within this time.
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddIdentityCookies(cookies =>
            {
                cookies.ApplicationCookie!.Configure(o =>
                {
                    o.LoginPath = "/account/login";
                    o.AccessDeniedPath = "/account/access-denied";
                    o.ExpireTimeSpan = TimeSpan.FromDays(14);
                    o.SlidingExpiration = true;
                    // The passkey scripts and the live line call addresses that are not pages: answer "not signed in" with 401, not with the login page.
                    o.Events.OnRedirectToLogin = context =>
                    {
                        if (context.Request.Path.StartsWithSegments("/account/passkey") || context.Request.Path.StartsWithSegments("/live"))
                            Bare(context.HttpContext, StatusCodes.Status401Unauthorized);
                        else context.Response.Redirect(context.RedirectUri);
                        return Task.CompletedTask;
                    };
                    // A signed-in person who may not use a screen: pages send them to the "not for your role" screen,
                    // but anything that changes data (a POST) or downloads a file answers a plain 403 the scripts can read.
                    o.Events.OnRedirectToAccessDenied = context =>
                    {
                        var isPage = HttpMethods.IsGet(context.Request.Method) && !context.Request.Path.StartsWithSegments("/admin/ai-documents/download");
                        if (isPage) context.Response.Redirect(context.RedirectUri);
                        else Bare(context.HttpContext, StatusCodes.Status403Forbidden);
                        return Task.CompletedTask;
                    };
                });
            });
        services.AddAuthorization();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IStaffAccountService, StaffAccountService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ISignUpCodeService, SignUpCodeService>();
        services.AddScoped<IHomeCityService, HomeCityService>();
        services.AddScoped<ISignUpMemory, SignUpMemory>();
        services.AddMemoryCache();
        services.AddSingleton<INameChecks, NameChecks>();
        services.AddScoped<INameReviewService, NameReviewService>();
        services.AddScoped<IPersonPhotoService, PersonPhotoService>();
        services.AddScoped<IPasskeyService, PasskeyService>();
        services.AddSingleton<SeenToday>();
        services.AddScoped<ILastSeen, LastSeen>();
    }

    // The "not found" page is shown for empty error replies; this one stays bare so scripts see the number.
    private static void Bare(HttpContext http, int status)
    {
        if (http.Features.Get<IStatusCodePagesFeature>() is { } pages) pages.Enabled = false;
        http.Response.StatusCode = status;
    }
}
