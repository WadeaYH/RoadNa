using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;

namespace RoadNa.Web.Services.Email;

/// <summary>Sends a message by email: through SMTP when it is switched on, otherwise its plain text goes into the log.</summary>
public interface IEmailService
{
    Task SendAsync(string to, EmailMessage message);
    /// <summary>For a message with a code in it. Says whether it could be sent, and its words never stand in the log (only in Development while email is off).</summary>
    Task<bool> SendSecretAsync(string to, EmailMessage message);
    /// <summary>A visitor's letter. Says whether the mail server took it. The letter and both addresses never stand in the log, also not while email is off.</summary>
    /// <param name="replyTo">The visitor. Our own address stays the sender, and Reply writes to the visitor.</param>
    Task<bool> SendLetterAsync(string to, string replyTo, string subject, string body);
}

/// <summary>Used when SMTP is off: nothing leaves the computer, the message is written to the log so you can read the link.</summary>
public sealed class LogEmailService(ILogger<LogEmailService> logger, IHostEnvironment host) : IEmailService
{
    public Task SendAsync(string to, EmailMessage message)
    {
        logger.LogInformation("EMAIL to {To} | {Subject}\n{Body}", to, message.Subject, message.Text);
        return Task.CompletedTask;
    }

    public async Task<bool> SendSecretAsync(string to, EmailMessage message)
    {
        if (!host.IsDevelopment()) return false;
        await SendAsync(to, message);
        return true;
    }

    public Task<bool> SendLetterAsync(string to, string replyTo, string subject, string body)
    {
        logger.LogWarning("A letter was not sent: email is off (SMTP_ENABLED).");
        return Task.FromResult(false);
    }
}

/// <summary>Real email over SMTP, encrypted: port 465 (TLS from the start) or 587 (STARTTLS). Gmail needs an app password.</summary>
public sealed class SmtpEmailService(IOptions<SmtpOptions> options, IHostEnvironment host, ILogger<SmtpEmailService> logger) : IEmailService
{
    private static readonly TimeSpan SendLimit = TimeSpan.FromSeconds(15);

    public async Task SendAsync(string to, EmailMessage message)
    {
        // The seeded test accounts end in .test, a domain that cannot receive mail: sending there only bounces.
        // Its words are not written down either, they can hold a link: with real email on, no link stands in the log.
        if (IsTest(to)) logger.LogInformation("Email \"{Subject}\" was not sent: .test addresses get no real email", message.Subject);
        else await TrySendAsync(to, message);
    }

    // The page shows the code of a .test address in Development, so nothing is written down here.
    public async Task<bool> SendSecretAsync(string to, EmailMessage message) => IsTest(to) ? host.IsDevelopment() : await TrySendAsync(to, message);

    public async Task<bool> SendLetterAsync(string to, string replyTo, string subject, string body)
    {
        if (IsTest(to)) return false;   // nobody would read it there
        try { await DeliverAsync(() => Write(options.Value, to, subject, body, replyTo)); }
        catch (Exception error)
        {
            // Only the kind of error: its own words can hold an address.
            logger.LogError("A letter could not be sent ({Error})", error.GetType().Name);
            return false;
        }
        return true;
    }

    private static bool IsTest(string to) => to.EndsWith(".test", StringComparison.OrdinalIgnoreCase);

    private async Task<bool> TrySendAsync(string to, EmailMessage message)
    {
        try { await DeliverAsync(() => Write(options.Value, to, message)); }
        catch (Exception error)
        {
            // Not rethrown: an error page only for real accounts would tell a stranger which emails are registered.
            logger.LogError(error, "Email \"{Subject}\" could not be sent", message.Subject);
            return false;
        }
        return true;
    }

    /// <summary>A letter, only plain text. The sender is always our own address. A visitor only ever stands in Reply-To.</summary>
    public static MimeMessage Write(SmtpOptions smtp, string to, string subject, string body, string? replyTo)
    {
        var message = Write(smtp, to, subject, new TextPart("plain") { Text = body });
        if (replyTo is not null) message.ReplyTo.Add(MailboxAddress.Parse(replyTo));
        return message;
    }

    /// <summary>One of our own emails: plain text and HTML together, and the pictures inside it. Nothing is loaded from the site, so opening it tells us nothing.</summary>
    public static MimeMessage Write(SmtpOptions smtp, string to, EmailMessage email)
    {
        var body = new BodyBuilder { TextBody = email.Text, HtmlBody = email.Html };
        foreach (var picture in email.Pictures)
            body.LinkedResources.Add($"{picture}.png", EmailFiles.Picture(picture), new ContentType("image", "png")).ContentId = EmailFiles.ContentId(picture);
        return Write(smtp, to, email.Subject, body.ToMessageBody());
    }

    private static MimeMessage Write(SmtpOptions smtp, string to, string subject, MimeEntity body)
    {
        var message = new MimeMessage { Subject = subject, Body = body };
        message.From.Add(new MailboxAddress(smtp.FromName, smtp.From));
        message.To.Add(MailboxAddress.Parse(to));
        return message;
    }

    private async Task DeliverAsync(Func<MimeMessage> write)
    {
        var smtp = options.Value;
        using var message = write();
        using var limit = new CancellationTokenSource(SendLimit);
        using var client = new SmtpClient();
        await client.ConnectAsync(smtp.Host, smtp.Port, smtp.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, limit.Token);
        await client.AuthenticateAsync(smtp.User, smtp.Password, limit.Token);
        await client.SendAsync(message, limit.Token);
        try { await client.DisconnectAsync(true, limit.Token); }
        catch (Exception) { /* It was sent already, so a bad goodbye does not make it a failure. */ }
    }
}

public sealed class EmailModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<LogEmailService>();
        services.AddScoped<SmtpEmailService>();
        services.AddScoped<IEmailService>(provider => provider.GetRequiredService<IOptions<SmtpOptions>>().Value.Enabled
            ? provider.GetRequiredService<SmtpEmailService>()
            : provider.GetRequiredService<LogEmailService>());
    }
}
