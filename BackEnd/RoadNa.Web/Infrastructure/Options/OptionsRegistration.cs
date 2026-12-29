using DotNetEnv;

namespace RoadNa.Web.Infrastructure.Options;

public static class OptionsRegistration
{
    /// <summary>
    /// Reads the .env values once at startup and registers them as injectable options
    /// (IOptions&lt;UploadOptions&gt; and so on). A real environment variable wins over the file.
    /// </summary>
    public static IServiceCollection AddAppOptionsFromEnv(this IServiceCollection services)
    {
        services.Configure<AppOptions>(o => o.PublicUrl = Env.GetString("PUBLIC_URL", o.PublicUrl).TrimEnd('/'));

        services.Configure<UploadOptions>(o =>
        {
            o.RootPath = Env.GetString("UPLOAD_ROOT_PATH", o.RootPath);
            o.MaxMb = Env.GetInt("UPLOAD_MAX_MB", o.MaxMb);
            o.AllowedExtensions = Env.GetString("UPLOAD_ALLOWED_EXTENSIONS", string.Join(",", o.AllowedExtensions))
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(e => e.StartsWith('.') ? e.ToLowerInvariant() : "." + e.ToLowerInvariant())
                .ToArray();
        });

        services.Configure<AiDocumentOptions>(o =>
        {
            o.RootPath = Env.GetString("AI_DOCUMENT_ROOT_PATH", o.RootPath);
            o.MaxMb = Env.GetInt("AI_DOCUMENT_MAX_MB", o.MaxMb);
        });

        services.Configure<AiServiceOptions>(o =>
        {
            o.BaseUrl = Env.GetString("AI_SERVICE_BASE_URL", o.BaseUrl);
            o.Model = Env.GetString("AI_SERVICE_MODEL", o.Model);
            o.ApiKey = Env.GetString("AI_SERVICE_API_KEY", o.ApiKey);
            o.TimeoutSeconds = Env.GetInt("AI_SERVICE_TIMEOUT_SECONDS", o.TimeoutSeconds);
            o.ReadsVehiclePhotos = Env.GetBool("AI_READS_VEHICLE_PHOTOS", o.ReadsVehiclePhotos);
        });

        services.Configure<SmtpOptions>(o =>
        {
            o.Enabled = Env.GetBool("SMTP_ENABLED", o.Enabled);
            o.Host = Env.GetString("SMTP_HOST", o.Host);
            o.Port = Env.GetInt("SMTP_PORT", o.Port);
            o.User = Env.GetString("SMTP_USER", o.User);
            o.Password = Env.GetString("SMTP_PASSWORD", o.Password);
            o.From = Env.GetString("SMTP_FROM", o.From);
            o.FromName = Env.GetString("SMTP_FROM_NAME", o.FromName);
        });

        services.Configure<ContactOptions>(o => o.To = Env.GetString("CONTACT_EMAIL_TO", o.To));

        services.Configure<SignUpOptions>(o => o.CodeKey = Env.GetString("SIGN_UP_CODE_KEY", o.CodeKey).Trim());

        services.Configure<SeedOptions>(o =>
        {
            o.TestUsers = Env.GetBool("SEED_TEST_USERS", o.TestUsers);
            o.TestPassword = Env.GetString("SEED_TEST_PASSWORD", o.TestPassword);
        });

        return services;
    }
}
