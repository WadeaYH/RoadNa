using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.ViewModels.Account;

// What each account screen shows and sends. Field names match the form fields (model binding ignores case).

public class LoginViewModel
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    /// <summary>Where to go after signing in: a local address, or the word "vote" (back to the landing page vote).</summary>
    public string? Next { get; set; }
    public string? Error { get; set; }
    public string? Notice { get; set; }
}

public class RegisterViewModel
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
    public string Phone { get; set; } = "";
    public int? City { get; set; }
    public int? Area { get; set; }
    public bool Certify { get; set; }
    public SignUpPlaces Places { get; set; } = new([], []);
    // The next two are only shown. The server asks again itself before it makes an account, whatever a form sends.
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public bool EmailConfirmed { get; set; }
    /// <summary>Why no code can be sent now, or null.</summary>
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? CodesClosed { get; set; }
    public List<string> Errors { get; set; } = [];
    /// <summary>The step the page opens at (1 to 4): the first one the server refused something in.</summary>
    public int Step { get; private set; } = 1;

    public void Refuse(string? code, string why)
    {
        var step = code switch { "Certify" => 4, "City" or "Area" => 3, not null when code.StartsWith("Password") => 2, _ => 1 };
        Step = Errors.Count == 0 ? step : Math.Min(Step, step);
        Errors.Add(why);
    }
}

public class ForgotPasswordViewModel
{
    public string Email { get; set; } = "";
}

public class CheckEmailViewModel
{
    public string Email { get; set; } = "";
    /// <summary>False when this site cannot send emails; the page then says so.</summary>
    public bool EmailOn { get; set; }
    /// <summary>The reset link, shown only while developing and only when no email can arrive.</summary>
    public string? DevLink { get; set; }
}

public class ResetPasswordViewModel
{
    public string Email { get; set; } = "";
    public string Token { get; set; } = "";
    public string NewPassword { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
    public List<string> Errors { get; set; } = [];
}

public class SecurityViewModel
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public List<RoadNa.Web.Services.Auth.PasskeyInfo> Passkeys { get; set; } = [];
}
