using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Services.Auth;

public sealed record PasskeyInfo(string Id, string Name, DateTimeOffset CreatedAt);

/// <summary>
/// Passkeys: sign in with Face ID, a fingerprint or Windows Hello instead of a password.
/// The phone or laptop keeps the private key and unlocks it with the face or finger; the server only stores the
/// public key, so it never sees a face. Each passkey is stored with one account, and its id is unique across all accounts.
/// </summary>
public interface IPasskeyService
{
    /// <summary>Step 1 of adding a passkey: the options the browser needs, as JSON.</summary>
    Task<string> StartRegistrationAsync(AppUser user);
    /// <summary>Step 2: check what the browser made and save it for this account.</summary>
    Task<IdentityResult> FinishRegistrationAsync(AppUser user, string credentialJson, string name);
    /// <summary>Step 1 of signing in: the options the browser needs, as JSON. No account is needed yet.</summary>
    Task<string> StartSignInAsync();
    /// <summary>Step 2: check the answer and sign the person in.</summary>
    Task<bool> SignInAsync(string credentialJson);
    Task<List<PasskeyInfo>> ListAsync(AppUser user);
    Task<IdentityResult> RemoveAsync(AppUser user, string id);
}

public sealed class PasskeyService(SignInManager<AppUser> signIn, UserManager<AppUser> users, TimeProvider clock) : IPasskeyService
{
    public async Task<string> StartRegistrationAsync(AppUser user)
    {
        var person = new PasskeyUserEntity { Id = user.Id.ToString(), Name = user.Email ?? user.UserName ?? "", DisplayName = user.FullName };
        return await signIn.MakePasskeyCreationOptionsAsync(person);
    }

    public async Task<IdentityResult> FinishRegistrationAsync(AppUser user, string credentialJson, string name)
    {
        var attestation = await signIn.PerformPasskeyAttestationAsync(credentialJson);
        if (!attestation.Succeeded)
            return IdentityResult.Failed(new IdentityError { Description = "The passkey could not be checked. Try again." });

        attestation.Passkey.Name = string.IsNullOrWhiteSpace(name) ? "My passkey" : name.Trim();
        return await users.AddOrUpdatePasskeyAsync(user, attestation.Passkey);
    }

    public async Task<string> StartSignInAsync() => await signIn.MakePasskeyRequestOptionsAsync(null);

    public async Task<bool> SignInAsync(string credentialJson)
    {
        // A person whose account is turned off cannot sign in, whichever way they try.
        var user = await OwnerAsync(credentialJson);
        if (user is not { IsActive: true }) return false;
        var result = await signIn.PasskeySignInAsync(credentialJson);
        if (!result.Succeeded) return false;

        user.LastLoginAt = clock.GetUtcNow().UtcDateTime;
        await users.UpdateAsync(user);
        return true;
    }

    // Whose passkey the browser answered with. It only names the account: the signature is checked by PasskeySignInAsync.
    private async Task<AppUser?> OwnerAsync(string credentialJson)
    {
        try
        {
            using var answer = JsonDocument.Parse(credentialJson);
            return answer.RootElement.TryGetProperty("id", out var id) && id.GetString() is { Length: > 0 } text
                ? await users.FindByPasskeyIdAsync(FromBase64Url(text)) : null;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    public async Task<List<PasskeyInfo>> ListAsync(AppUser user)
    {
        var keys = await users.GetPasskeysAsync(user);
        return keys.Select(k => new PasskeyInfo(Base64Url(k.CredentialId), k.Name ?? "Passkey", k.CreatedAt)).ToList();
    }

    public async Task<IdentityResult> RemoveAsync(AppUser user, string id) =>
        await users.RemovePasskeyAsync(user, FromBase64Url(id));

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string text)
    {
        var s = text.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}
