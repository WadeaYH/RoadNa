using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Email;

/// <summary>Sends a message by email. Today it only writes it to the log; a real SMTP version replaces it later.</summary>
public interface IEmailService
{
    Task SendAsync(string to, string subject, string body);
}

/// <summary>
/// The development version: nothing leaves the computer, the message is written to the log so you can read the link.
/// To send real email later, write a class that implements <see cref="IEmailService"/> with SmtpOptions and register it instead.
/// </summary>
public sealed class LogEmailService(ILogger<LogEmailService> logger) : IEmailService
{
    public Task SendAsync(string to, string subject, string body)
    {
        logger.LogInformation("EMAIL to {To} | {Subject}\n{Body}", to, subject, body);
        return Task.CompletedTask;
    }
}

public sealed class EmailModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration) =>
        services.AddScoped<IEmailService, LogEmailService>();
}
