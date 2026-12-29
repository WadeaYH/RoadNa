using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Email;

namespace RoadNa.Web.Services.Contact;

/// <summary>What a letter can be about. A broken street is not a letter: the page sends that person to the report.</summary>
public static class LetterKinds
{
    public const string Street = "street", Report = "report", City = "city", Website = "website", Other = "other";
    public static readonly IReadOnlyList<(string Key, string Label)> All =
        [(Street, "A broken street"), (Report, "My report"), (City, "My city wants to join"), (Website, "The website"), (Other, "Something else")];
}

/// <param name="Extra">The report number, or the city and the job there. Other letters have none.</param>
/// <param name="Trap">A field that people cannot see. Only a program fills it in.</param>
public sealed record Letter(string? Kind, string? Name, string? Email, string? Extra, string? Message, string? Trap = null);

/// <param name="Field">The field to correct ("name", "email", ...), or null when it is not about one field.</param>
public sealed record LetterAnswer(bool Sent, string? Error = null, string? Field = null);

/// <summary>
/// A letter from the Contact us page. It goes out as one email and is kept nowhere: not in the database and not in the log.
/// "Sent" is only said when the mail server took it.
/// </summary>
public interface IContactService
{
    /// <param name="visitor">The visitor's address on the network, only to count their letters.</param>
    Task<LetterAnswer> SendAsync(Letter letter, string visitor);
}

public sealed class ContactService(IEmailService email, IOptions<ContactOptions> options, LetterLimits limits) : IContactService
{
    public const int MostName = 80, MostEmail = 200, MostExtra = 120, LeastMessage = 10, MostMessage = 1000;
    public const string NotSent = "Your letter was not sent. Your text is still here, so please try again in a few minutes.";

    public async Task<LetterAnswer> SendAsync(Letter letter, string visitor)
    {
        // The program that filled the hidden field learns nothing, and a person whose browser did it is not told a lie.
        if (!string.IsNullOrEmpty(letter.Trap)) return new(false, NotSent);

        var kind = LetterKinds.All.FirstOrDefault(k => k.Key == letter.Kind);
        if (kind.Key is null) return new(false, "Choose what your letter is about.", "kind");
        if (kind.Key == LetterKinds.Street) return new(false, "Send a report instead of a letter. It goes straight to the city.", "kind");

        // A line break in a name could start a new line in the email's head, so it is refused and not repaired.
        if (HasBreak(letter.Name)) return new(false, "Write your name on one line.", "name");
        var name = NameRules.Tidy(letter.Name);
        if (name.Length < 2) return new(false, "Write your name.", "name");
        if (name.Length > MostName) return new(false, $"Keep your name under {MostName} characters.", "name");

        var from = letter.Email?.Trim() ?? "";
        if (!IsEmail(from)) return new(false, "Write a full email address, like name@example.com.", "email");

        var extra = "";
        if (kind.Key is LetterKinds.Report or LetterKinds.City)
        {
            if (HasBreak(letter.Extra)) return new(false, "Write this on one line.", "extra");
            extra = letter.Extra?.Trim() ?? "";
            if (extra.Length < 2) return new(false, kind.Key == LetterKinds.Report ? "Write the number of your report." : "Write your city, and your job there.", "extra");
            if (extra.Length > MostExtra) return new(false, $"Keep this under {MostExtra} characters.", "extra");
        }

        var message = (letter.Message ?? "").ReplaceLineEndings("\n").Trim();
        if (message.Length < LeastMessage) return new(false, $"Write a little more, at least {LeastMessage} characters.", "message");
        if (message.Length > MostMessage) return new(false, $"Keep your message under {MostMessage:N0} characters.", "message");

        if (string.IsNullOrWhiteSpace(options.Value.To)) return new(false, NotSent);
        if (limits.Take(visitor) is { } full) return new(false, full);

        // The report number is not looked up. So the answer is the same for a number that exists and one that does not.
        var body = new StringBuilder().Append($"About: {kind.Label}\nName: {name}\nEmail: {from}\n");
        if (extra.Length > 0) body.Append(kind.Key == LetterKinds.Report ? "Report number (not checked): " : "City and job: ").Append(extra).Append('\n');
        body.Append('\n').Append(message).Append("\n\nSent from the Contact us page. Press Reply to answer this person.");

        var sent = false;
        try { sent = await email.SendLetterAsync(options.Value.To.Trim(), from, $"RoadNa letter: {kind.Label}", body.ToString()); }
        finally { if (!sent) limits.GiveBack(visitor); }
        return sent ? new(true) : new(false, NotSent);
    }

    private static bool HasBreak(string? text) => text?.Trim().Any(c => c is '\r' or '\n' or '\u0085' or '\u2028' or '\u2029' or '\v' or '\f') == true;

    private static bool IsEmail(string text) =>
        text.Length is > 5 and <= MostEmail && !text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c is '<' or '>' or ',' or ';' or '"')
        && MailAddress.TryCreate(text, out var mail) && mail.Address == text && mail.Host.Split('.') is { Length: > 1 } parts && parts.All(p => p.Length > 0) && parts[^1].Length > 1;
}

public sealed class ContactModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<LetterLimits>();
        services.AddScoped<IContactService, ContactService>();
    }
}
