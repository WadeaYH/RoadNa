using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Email;

/// <summary>The words of every email we send ourselves. The look stands in <see cref="EmailPage"/>. (A letter from Contact us is only plain text: ContactService.)</summary>
/// <remarks><c>site</c> is the public address of the site (AppOptions.PublicUrl).</remarks>
public static class Emails
{
    // The first two go out for the same press on the sign up page. They have the same person, so their size does not tell which one it was.
    public static EmailMessage SignUpCode(string code) => new EmailPage("Your code is ready.", $"It works for {SignUpCodeService.Minutes} minutes.", EmailPerson.Resident)
        .Say($"Write this code on the page where you started.")
        .Code(code)
        .Say($"It works for <b>{SignUpCodeService.Minutes} minutes</b>, one time. If you asked for a new code, only the newest one works.")
        .Note($"Do not give this code to anyone. We never ask for it by phone or message. If you did not ask for it, you can ignore this email.")
        .Finish("Your RoadNa code", $"You get this email because someone wrote this address on the RoadNa sign up page.");

    public static EmailMessage AlreadyAnAccount(string site) => new EmailPage("You already have an account.", "You can log in with this email.", EmailPerson.Resident)
        .Say($"Somebody wanted to create a RoadNa account with this email. You already have one, so nothing changed.")
        .Button("Log in", $"{site}/account/login")
        .Say($"Forgot your password? {new EmailLink("Choose a new one", ForgotPassword(site), Strong: true)}")
        .Note($"If it was not you, you can ignore this email. Your account is safe.")
        .Finish("You already have an account", $"You get this email because someone wrote this address on the RoadNa sign up page.");

    public static EmailMessage ResetPassword(string name, string link) => new EmailPage("Choose a new password.", $"The link works for {LinkTimes.Words(LinkTimes.Reset)}.", EmailPerson.Reviewer)
        .Say($"Hello {name},")
        .Say($"Press the button to choose a new password. It works for <b>{LinkTimes.Words(LinkTimes.Reset)}</b>, one time.")
        .Button("Choose a new password", link, copy: true)
        .Note($"If you did not ask for this, you can ignore this email. Your old password still works.")
        .Finish("Reset your RoadNa password", $"You get this email because someone asked for a new password for this account.");

    /// <param name="work">The role and the city: "Supervisor, Irbid".</param>
    public static EmailMessage StaffAccountReady(string name, string work, string address, string link, string site) => new EmailPage("Welcome to the team.", "Choose your password to start.", EmailPerson.Manager)
        .Say($"Hello {name},")
        .Say($"You have a RoadNa account for your work with the city.")
        .Box("Your work", work, $"Log in with {address}")
        .Say($"Choose your password to start. The button works for <b>{LinkTimes.Words(LinkTimes.First)}</b>, one time.")
        .Button("Choose my password", link, copy: true)
        .Note($"Too late? {new EmailLink("Ask for a new link", ForgotPassword(site))} with this email address.")
        .Finish("Your RoadNa account is ready", $"You get this email because RoadNa made a staff account for this address. You do not know why? Ask your city.");

    public static EmailMessage PasswordChanged(string name, DateTime changedAtUtc, string site) => new EmailPage("Your password was changed.", "If it was you, there is nothing to do.", EmailPerson.Reviewer)
        .Say($"Hello {name},")
        .Box("Changed", $"{AmmanTime.Full(changedAtUtc)}, Jordan time")
        .Say($"If it was you, there is nothing to do.")
        .Say($"<b>It was not you?</b> Choose a new password now.")
        .Button("Choose a new password", ForgotPassword(site))
        .Note($"We never ask for your password by email, phone or message.")
        .Finish("Your RoadNa password was changed", $"We always send this email when a password changes. It keeps your account safe.");

    /// <param name="page">The person's notifications page, where this email is also turned off.</param>
    public static EmailMessage StaffMessage(string title, string name, string reference, string body, string page) => new EmailPage($"{title}.", reference, EmailPerson.Supervisor)
        .Say($"Hello {name},")
        .Message(reference, body)
        .Button("Open my notifications", page)
        .Note($"For your safety, you log in before you see the job.")
        .Finish($"{title}: {reference}", $"You get this email because you turned it on. {new EmailLink("Turn it off on your notifications page", page)}.");

    private static string ForgotPassword(string site) => $"{site}/account/forgot-password";
}
