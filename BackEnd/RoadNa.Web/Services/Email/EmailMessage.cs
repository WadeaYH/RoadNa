namespace RoadNa.Web.Services.Email;

/// <summary>One of our own emails, ready to send: the same words as HTML and as plain text, and the pictures the HTML shows. Made by <see cref="EmailPage"/>.</summary>
public sealed record EmailMessage(string Subject, string Text, string Html, IReadOnlyList<string> Pictures)
{
    // A record writes out all its values. A code or a link must not reach the log that way.
    public override string ToString() => Subject;
}

/// <summary>A person of the city at the top of an email. <see cref="Width"/>: the picture is shown 150 px high.</summary>
public sealed record EmailPerson(string Picture, int Width)
{
    public static readonly EmailPerson Resident = new("resident", 140), Reviewer = new("reviewer", 160), Manager = new("manager", 146), Supervisor = new("supervisor", 130);
}

/// <summary>The files in Services/Email/Layout. They are built into the program, so an email needs nothing from the website.</summary>
public static class EmailFiles
{
    public const string Logo = "logo";
    public static readonly string Layout = System.Text.Encoding.UTF8.GetString(Read("layout.html"));
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Pictures = new();

    public static byte[] Picture(string name) => Pictures.GetOrAdd(name, n => Read($"{n}.png"));

    /// <summary>The name a picture has inside the email: the HTML asks for "cid:" and this.</summary>
    public static string ContentId(string picture) => $"{picture}@roadna";

    private static byte[] Read(string file)
    {
        using var stream = typeof(EmailFiles).Assembly.GetManifestResourceStream($"email/{file}") ?? throw new InvalidOperationException($"The email file {file} is not built in.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
