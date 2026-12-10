using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Controllers;

public record PasskeyCredentialRequest(string Credential, string? Name);
public record PasskeyRemoveRequest(string Id);

/// <summary>
/// The JSON addresses the passkey script (wwwroot/js/account/passkey.js) talks to.
/// Adding and removing a passkey needs a signed-in person; signing in with one does not.
/// </summary>
[Route("account/passkey")]
public class PasskeyController(IPasskeyService passkeys, UserManager<AppUser> users) : Controller
{
    // POST /account/passkey/registration-options
    [Authorize]
    [HttpPost("registration-options")]
    public async Task<IActionResult> RegistrationOptions()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        return Content(await passkeys.StartRegistrationAsync(user), "application/json");
    }

    // POST /account/passkey/register
    [Authorize]
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] PasskeyCredentialRequest request)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        var result = await passkeys.FinishRegistrationAsync(user, request.Credential, request.Name ?? "");
        return result.Succeeded ? Ok() : BadRequest(new { error = result.Errors.FirstOrDefault()?.Description ?? "The passkey was not saved." });
    }

    // POST /account/passkey/login-options
    [HttpPost("login-options")]
    public async Task<IActionResult> LoginOptions() => Content(await passkeys.StartSignInAsync(), "application/json");

    // POST /account/passkey/login
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] PasskeyCredentialRequest request)
    {
        var ok = await passkeys.SignInAsync(request.Credential);
        return ok ? Ok(new { redirect = "/account/continue" }) : Unauthorized(new { error = "This passkey is not known here." });
    }

    // POST /account/passkey/remove
    [Authorize]
    [HttpPost("remove")]
    public async Task<IActionResult> Remove([FromBody] PasskeyRemoveRequest request)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        var result = await passkeys.RemoveAsync(user, request.Id);
        return result.Succeeded ? Ok() : BadRequest(new { error = "The passkey could not be removed." });
    }
}
