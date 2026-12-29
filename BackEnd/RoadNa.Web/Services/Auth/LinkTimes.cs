using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Services.Auth;

/// <summary>How long the links in our emails work. The one place to change it: the emails and the pages say it with <see cref="Words"/>.</summary>
public static class LinkTimes
{
    /// <summary>"Forgot your password?"</summary>
    public static readonly TimeSpan Reset = TimeSpan.FromMinutes(30);
    /// <summary>The first link of a new staff member. An account made on Thursday still works on Sunday.</summary>
    public static readonly TimeSpan First = TimeSpan.FromDays(3);

    /// <summary>"30 minutes", "24 hours" or "3 days".</summary>
    public static string Words(TimeSpan time) =>
        time.TotalDays >= 2 && time.TotalDays % 1 == 0 ? $"{time.TotalDays:0} days"
        : time.TotalHours >= 2 && time.TotalHours % 1 == 0 ? $"{time.TotalHours:0} hours"
        : $"{time.TotalMinutes:0} minutes";
}

public sealed class FirstLinkOptions : DataProtectionTokenProviderOptions
{
    public FirstLinkOptions() => (Name, TokenLifespan) = (FirstLinkTokenProvider.Provider, LinkTimes.First);
}

/// <summary>
/// The tokens of the first link. Its own kind, with its own name: only this link works longer, and a reset token never becomes one.
/// Like a reset token it holds the account's security stamp, so it stops when a password is chosen or the account is turned off.
/// </summary>
public sealed class FirstLinkTokenProvider(IDataProtectionProvider protection, IOptions<FirstLinkOptions> options, ILogger<DataProtectorTokenProvider<AppUser>> logger)
    : DataProtectorTokenProvider<AppUser>(protection, options, logger)
{
    public const string Provider = "FirstLink", Purpose = "ChooseFirstPassword";
}
