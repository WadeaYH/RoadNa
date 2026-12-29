namespace RoadNa.Web.Infrastructure.Options;

// Typed settings that come from the .env file (see .env.example). Nothing here is a secret
// by default: real passwords and keys live only in the local .env, which git ignores.

/// <summary>The public address of the site. The ONE place to change it.</summary>
public sealed class AppOptions
{
    public string PublicUrl { get; set; } = "http://localhost:5180";
}

/// <summary>Where report and work photos are stored, and which files are accepted.</summary>
public sealed class UploadOptions
{
    public string RootPath { get; set; } = "App_Data/uploads";
    public int MaxMb { get; set; } = 10;
    public string[] AllowedExtensions { get; set; } = [".jpg", ".jpeg", ".png"];
    public long MaxBytes => MaxMb * 1024L * 1024L;
}

/// <summary>Where the files the staff AI chat reads are kept (outside wwwroot, never served as pages) and how big they may be.</summary>
public sealed class AiDocumentOptions
{
    public string RootPath { get; set; } = "App_Data/ai-documents";
    public int MaxMb { get; set; } = 20;
    public long MaxBytes => MaxMb * 1024L * 1024L;
}

/// <summary>The AIService that classifies reports, reassesses rejected work and writes summaries.</summary>
public sealed class AiServiceOptions
{
    public string BaseUrl { get; set; } = "http://localhost:8000";
    public string Model { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public int TimeoutSeconds { get; set; } = 60;
    /// <summary>The model suggests the kind and the plate of a vehicle from its photos. Off until its test with real photos was seen.</summary>
    public bool ReadsVehiclePhotos { get; set; }
    public bool Configured => !string.IsNullOrWhiteSpace(BaseUrl);

    /// <summary>
    /// The full address of one path of the service. "localhost" is asked as 127.0.0.1: Windows tries the other kind of address (::1) first, where the service does not listen,
    /// and that costs 2 seconds on every call.
    /// </summary>
    public Uri Address(string path)
    {
        var address = new UriBuilder(BaseUrl.TrimEnd('/') + "/" + path);
        if (address.Host == "localhost") address.Host = "127.0.0.1";
        return address.Uri;
    }
}

/// <summary>Email for status updates. When SMTP is off, nothing is sent.</summary>
public sealed class SmtpOptions
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "";
    public string FromName { get; set; } = "RoadNa JO";
}

/// <summary>Where the letters of the Contact us page go (CONTACT_EMAIL_TO). Without it the page says that a letter could not be sent.</summary>
public sealed class ContactOptions
{
    public string To { get; set; } = "";
}

/// <summary>The secret behind the email codes of sign up. It is not in the database, so a copy of the database does not give the codes away.</summary>
public sealed class SignUpOptions
{
    public string CodeKey { get; set; } = "";
}

/// <summary>Development-only accounts, one per role. They are created when Identity is added.</summary>
public sealed class SeedOptions
{
    public bool TestUsers { get; set; }
    public string TestPassword { get; set; } = "";
}
