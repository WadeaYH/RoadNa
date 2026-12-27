using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.ViewModels.Account;

namespace RoadNa.Web.Controllers;

/// <summary>
/// Sign in, register, password recovery and the security page (passkeys).
/// Thin on purpose: it reads the form, asks <see cref="IAuthService"/> to do the work and picks the next screen.
/// </summary>
public class AccountController(
    IAuthService auth,
    ISignUpCodeService codes,
    ISignUpMemory memory,
    IPasskeyService passkeys,
    UserManager<AppUser> users,
    ICurrentUser current,
    IWebHostEnvironment env,
    IOptions<SmtpOptions> smtp) : Controller
{
    // ---- Log in ---------------------------------------------------------------------------------------

    // /account/login
    [HttpGet]
    public IActionResult Login(string? next, string? returnUrl, bool registered = false, bool passwordUpdated = false)
    {
        if (current.IsSignedIn) return Redirect(RoleHome.For(current.Role));
        return View(new LoginViewModel
        {
            Next = returnUrl ?? next,
            Notice = registered ? "Your account is ready. Log in with the email and password you just chose."
                : next == "vote" ? "Log in to count your vote. You come straight back to it."
                : Request.Query.ContainsKey("signed-out") ? "You signed out." : null,
        });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        var outcome = await auth.SignInAsync(model.Email, model.Password, remember: false);
        if (outcome.Status == SignInStatus.Success)
            return Redirect(NextAddress(model.Next, outcome.Role));

        model.Password = "";
        model.Error = outcome.Status switch
        {
            SignInStatus.LockedOut => "Too many wrong passwords. Try again in 15 minutes, or reset your password.",
            SignInStatus.Disabled => "This account has been turned off. Contact your municipality.",
            _ => "The email or password is not right.",
        };
        return View(model);
    }

    // /account/logout  (a link in the menus; it only ends your own session)
    [HttpGet]
    public async Task<IActionResult> Logout()
    {
        await auth.SignOutAsync();
        return Redirect("/account/login?signed-out=1");
    }

    // /account/continue: after a passkey sign-in the browser asks where this person goes, by the same rule as a password sign-in.
    [HttpGet]
    public IActionResult Continue(string? next) => Redirect(current.IsSignedIn ? NextAddress(next, current.Role) : "/account/login");

    // /account/access-denied: signed in, but this screen is for another role.
    [HttpGet]
    public IActionResult AccessDenied() => Redirect(current.IsSignedIn ? RoleHome.For(current.Role) : "/account/login");

    // ---- Register -------------------------------------------------------------------------------------

    // /account/register
    [HttpGet]
    public async Task<IActionResult> Register()
    {
        // Signed in already: there is nothing to sign up for, and their city filter would hide the other cities.
        if (current.IsSignedIn) return Redirect(RoleHome.For(current.Role));
        return View(await WithPlacesAsync(new RegisterViewModel()));
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (current.IsSignedIn) return Redirect(RoleHome.For(current.Role));
        await WithPlacesAsync(model);
        if (model.Password != model.ConfirmPassword) model.Refuse("Password", "Your passwords do not match.");
        if (!model.Certify) model.Refuse("Certify", "Please confirm that you live or run a business in the municipality.");

        if (model.Errors.Count == 0)
        {
            var result = await auth.RegisterResidentAsync(new RegisterRequest(model.FullName, model.Email, model.Password, model.Phone, model.City, model.Area, memory.Browser, memory.FoundCities));
            if (result.Succeeded)
            {
                memory.Forget();
                return RedirectToAction(nameof(Login), new { registered = true });
            }
            foreach (var error in result.Errors) model.Refuse(error.Code, error.Description);
        }
        model.EmailConfirmed = await codes.FindConfirmedAsync(model.Email, memory.Browser) is not null;
        return View(model);
    }

    // ---- Forgot password ------------------------------------------------------------------------------

    // /account/forgot-password
    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        var link = await auth.SendPasswordResetAsync(model.Email);
        // The same screen whether or not the email exists, so nobody can use it to find out who has an account.
        TempData["ResetEmail"] = model.Email;
        // Shown only when no email can arrive: SMTP is off, or it is a seeded .test account.
        if (env.IsDevelopment() && (!smtp.Value.Enabled || model.Email.Trim().EndsWith(".test", StringComparison.OrdinalIgnoreCase)))
            TempData["DevLink"] = link;
        return RedirectToAction(nameof(CheckEmail));
    }

    // /account/check-email
    [HttpGet]
    public IActionResult CheckEmail() => View(new CheckEmailViewModel
    {
        Email = TempData["ResetEmail"] as string ?? "",
        EmailOn = smtp.Value.Enabled,
        DevLink = TempData["DevLink"] as string,
    });

    // ---- Reset password -------------------------------------------------------------------------------

    // /account/reset-password?email=...&token=...
    [HttpGet]
    public IActionResult ResetPassword(string? email, string? token) =>
        // Without the link from the email the form can only fail, so the person starts by asking for a link.
        string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token)
            ? RedirectToAction(nameof(ForgotPassword))
            : View(new ResetPasswordViewModel { Email = email, Token = token });

    [HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (model.NewPassword != model.ConfirmPassword)
            model.Errors.Add("Your passwords do not match.");
        else
        {
            var result = await auth.ResetPasswordAsync(model.Email, model.Token, model.NewPassword);
            if (result.Succeeded) return RedirectToAction(nameof(PasswordUpdated));
            model.Errors.AddRange(result.Errors.Select(e => e.Description));
        }
        return View(model);
    }

    // /account/password-updated
    [HttpGet]
    public IActionResult PasswordUpdated() => View();

    // ---- Security: passkeys ---------------------------------------------------------------------------

    // /account/security
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Security()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));
        return View(new SecurityViewModel { FullName = user.FullName, Email = user.Email ?? "", Passkeys = await passkeys.ListAsync(user) });
    }

    private async Task<RegisterViewModel> WithPlacesAsync(RegisterViewModel model)
    {
        model.Places = await auth.GetSignUpPlacesAsync();
        model.CodesClosed = codes.Closed;
        // With one open city there is nothing to choose.
        if (model.Places.Open.Count == 1) model.City = model.Places.Open[0].Id;
        return model;
    }

    // Only local addresses are followed, so a link cannot send someone to another site after signing in.
    private string NextAddress(string? next, string? role)
    {
        if (next == "vote" && role == "resident") return "/public/landing#proposal";
        if (!string.IsNullOrEmpty(next) && Url.IsLocalUrl(next)) return next;
        return RoleHome.For(role);
    }
}
