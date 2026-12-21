using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;

namespace RoadNa.Web.Services.Email;

/// <summary>Sends a message by email: through SMTP when it is switched on, otherwise into the log.</summary>
public interface IEmailService
{
    Task SendAsync(string to, string subject, string body);
}

/// <summary>Used when SMTP is off: nothing leaves the computer, the message is written to the log so you can read the link.</summary>
public sealed class LogEmailService(ILogger<LogEmailService> logger) : IEmailService
{
    public Task SendAsync(string to, string subject, string body)
    {
        logger.LogInformation("EMAIL to {To} | {Subject}\n{Body}", to, subject, body);
        return Task.CompletedTask;
    }
}

/// <summary>Real email over SMTP, encrypted: port 465 (TLS from the start) or 587 (STARTTLS). Gmail needs an app password.</summary>
public sealed class SmtpEmailService(IOptions<SmtpOptions> options, LogEmailService log, ILogger<SmtpEmailService> logger) : IEmailService
{
    private static readonly TimeSpan SendLimit = TimeSpan.FromSeconds(15);

    public async Task SendAsync(string to, string subject, string body)
    {
        // The seeded test accounts end in .test, a domain that cannot receive mail: sending there only bounces.
        if (to.EndsWith(".test", StringComparison.OrdinalIgnoreCase))
        {
            await log.SendAsync(to, subject, body);
            return;
        }

        var smtp = options.Value;
        try
        {
            var message = new MimeMessage { Subject = subject, Body = new TextPart("plain") { Text = body } };
            message.From.Add(new MailboxAddress(smtp.FromName, smtp.From));
            message.To.Add(MailboxAddress.Parse(to));

            using var limit = new CancellationTokenSource(SendLimit);
            using var client = new SmtpClient();
            await client.ConnectAsync(smtp.Host, smtp.Port, smtp.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, limit.Token);
            await client.AuthenticateAsync(smtp.User, smtp.Password, limit.Token);
            await client.SendAsync(message, limit.Token);
            await client.DisconnectAsync(true, limit.Token);
        }
        catch (Exception error)
        {
            // Not rethrown: an error page only for real accounts would tell a stranger which emails are registered.
            logger.LogError(error, "Email \"{Subject}\" could not be sent", subject);
        }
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
