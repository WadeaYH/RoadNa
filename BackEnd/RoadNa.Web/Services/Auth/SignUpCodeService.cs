using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Email;

namespace RoadNa.Web.Services.Auth;

/// <summary>What the page gets after "Send a code". <see cref="Browser"/>: the random word for this browser's cookie. <see cref="Shown"/>: the message itself, only in Development when no email can arrive.</summary>
public sealed record CodeSent(string? Browser, bool Confirmed = false, string? Shown = null);

/// <summary>
/// The email code of sign up. An account is only made for an email whose code was written in the same browser within the last hour.
/// Nothing here says whether an email already has an account: the page gets the same words, and that person gets another email.
/// </summary>
public interface ISignUpCodeService
{
    /// <summary>Why no code can be sent now (no key, or email is off), or null when it can.</summary>
    string? Closed { get; }
    Task<Result<CodeSent>> SendAsync(string? email, string? browser);
    Task<Result> CheckAsync(string? email, string? code, string? browser);
    /// <summary>The confirmed code of this email in this browser that can still make an account, or null.</summary>
    Task<SignUpCode?> FindConfirmedAsync(string? email, string? browser);
    /// <summary>An account was made with it. False when that already happened.</summary>
    Task<bool> UseAsync(SignUpCode code);
    /// <summary>For the background worker: rows older than a day.</summary>
    Task<int> RemoveOldAsync();
}

public sealed class SignUpCodeService(
    ISignUpCodeRepository codes,
    UserManager<AppUser> users,
    IEmailService email,
    IOptions<SignUpOptions> options,
    IOptions<SmtpOptions> smtp,
    IOptions<AppOptions> app,
    IHostEnvironment host,
    TimeProvider clock) : ISignUpCodeService
{
    public const int Minutes = 10, MostTries = 5, WaitSeconds = 60, MostInAnHour = 5;
    private const string NotNow = "RoadNa cannot send codes now, so you cannot create an account. Please try again later.";
    private const string NewOne = " Press \"Send a new code\".";

    // Looking whether a code may go out and writing the new row is one step, so two presses at once send one email.
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public string? Closed => options.Value.CodeKey.Length < 32 || !smtp.Value.Enabled && !host.IsDevelopment() ? NotNow : null;

    public async Task<Result<CodeSent>> SendAsync(string? address, string? browser)
    {
        if (Closed is { } why) return Result<CodeSent>.Fail(why);
        if (Read(address) is not { } to) return Result<CodeSent>.Fail("Enter an email address such as name@example.com.");
        var key = Key(to);
        if (await FindConfirmedAsync(to, browser) is not null) return Result<CodeSent>.Ok(new CodeSent(null, Confirmed: true));

        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
        var word = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        // Always asked, and the rest is the same for everybody: the answer and its time do not tell a stranger who has an account.
        var known = await users.FindByEmailAsync(to) is not null;
        SignUpCode row;
        await OneAtATime.WaitAsync();
        try
        {
            var now = Now;
            if (await codes.NewestAsync(key) is { } last && (int)Math.Ceiling((last.SentAt.AddSeconds(WaitSeconds) - now).TotalSeconds) is > 0 and var wait)
                return Result<CodeSent>.Fail($"Wait {wait} {(wait == 1 ? "second" : "seconds")}, then ask for a new code.");
            if (await codes.CountSinceAsync(key, now.AddHours(-1)) >= MostInAnHour) return Result<CodeSent>.Fail("Too many codes for this email. Try again in an hour.");
            // For an email with an account the hash belongs to no code, so nothing that is written can be right.
            row = await codes.AddAsync(new SignUpCode { Email = key, SentAt = now, BrowserHash = Hash("browser", word), CodeHash = Hash(key, known ? word : code) });
        }
        finally { OneAtATime.Release(); }

        var (subject, body) = known
            ? ("You already have an account", $"Hello,\n\nSomebody wanted to create a RoadNa account with this email. You already have one.\nLog in here: {app.Value.PublicUrl}/account/login\n\nIf it was not you, ignore this message.")
            : ("Your RoadNa code", $"Hello,\n\nYour code is {code}. Write it on the sign up page. It works for {Minutes} minutes.\n\nIf you did not ask for this, ignore this message.");
        if (!await email.SendSecretAsync(to, subject, body))
        {
            await codes.RemoveAsync(row.Id);   // it does not count, and the code from before works again
            return Result<CodeSent>.Fail("We could not send the email. Try again in a moment.");
        }
        return Result<CodeSent>.Ok(new CodeSent(word, Shown: !host.IsDevelopment() || smtp.Value.Enabled && !IsTest(to) ? null
            : known ? "This email already has an account." : $"Your code is {code}."));
    }

    public async Task<Result> CheckAsync(string? address, string? written, string? browser)
    {
        if (Closed is { } why) return Result.Fail(why);
        if (Read(address) is not { } to) return Result.Fail("Enter an email address such as name@example.com.");
        if (Digits(written) is not { } code) return Result.Fail("Write the 6 numbers from the email.");
        if (await FindConfirmedAsync(to, browser) is not null) return Result.Ok();

        var key = Key(to);
        var row = await codes.NewestAsync(key);
        if (row is null || row.UsedAt is not null || row.ConfirmedAt is not null || !Same(row.BrowserHash, Hash("browser", browser ?? ""))) return Result.Fail("This code does not work here." + NewOne);
        if (Now > row.SentAt.AddMinutes(Minutes)) return Result.Fail("This code is too old." + NewOne);
        // The try is taken before the code is looked at.
        if (!await codes.TakeTryAsync(row.Id, MostTries)) return Result.Fail("Too many wrong codes." + NewOne);
        if (!Same(row.CodeHash, Hash(key, code)))
        {
            var left = MostTries - row.Tries - 1;
            return Result.Fail(left <= 0 ? "Too many wrong codes." + NewOne : $"This code is not right. You have {left} {(left == 1 ? "try" : "tries")} left.");
        }
        await codes.ConfirmAsync(row.Id, Now);
        return Result.Ok();
    }

    public async Task<SignUpCode?> FindConfirmedAsync(string? address, string? browser)
    {
        if (options.Value.CodeKey.Length < 32 || string.IsNullOrEmpty(browser) || Read(address) is not { } to) return null;
        return await codes.NewestAsync(Key(to)) is { ConfirmedAt: { } at, UsedAt: null } row && Now <= at.AddHours(1) && Same(row.BrowserHash, Hash("browser", browser)) ? row : null;
    }

    public Task<bool> UseAsync(SignUpCode code) => codes.UseAsync(code.Id, Now);

    public Task<int> RemoveOldAsync() => codes.RemoveOldAsync(Now.AddDays(-1));

    private static bool IsTest(string to) => to.EndsWith(".test", StringComparison.OrdinalIgnoreCase);
    private string Key(string to) => users.NormalizeEmail(to)!;

    private static string? Read(string? address)
    {
        var to = address?.Trim() ?? "";
        return to.Length is > 3 and <= 200 && MailAddress.TryCreate(to, out var mail) && mail.Address == to && mail.Host.Contains('.') ? to : null;
    }

    /// <summary>Six digits, also Arabic ones (٠ to ٩). Spaces, and the invisible marks a phone copies with them, are left out.</summary>
    public static string? Digits(string? written)
    {
        var code = new StringBuilder();
        foreach (var c in written ?? "")
        {
            if (char.IsDigit(c)) code.Append((int)char.GetNumericValue(c));
            else if (!char.IsWhiteSpace(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format) return null;
        }
        return code.Length == 6 ? code.ToString() : null;
    }

    // Keyed: a copy of the database alone is not enough to try all the codes. What it belongs to is part of it.
    private string Hash(string belongsTo, string secret) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.Value.CodeKey), Encoding.UTF8.GetBytes($"{belongsTo}\n{secret}")));

    private static bool Same(string one, string other) => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(one), Encoding.ASCII.GetBytes(other));
}
