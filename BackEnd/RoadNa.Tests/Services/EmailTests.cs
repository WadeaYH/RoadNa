using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Email;

namespace RoadNa.Tests.Services;

/// <summary>Our six emails: one look, HTML and plain text together, pictures inside, every value encoded, and nothing secret in the log. Nothing is sent.</summary>
public class EmailTests
{
    private const string Site = "https://roadna.example", Link = $"{Site}/account/reset-password?email=lina%40example.com&token=CfDJ8+secret/token==", Name = "Lina Omari";
    private static readonly SmtpOptions Smtp = new() { Enabled = true, Host = "127.0.0.1", Port = 1, From = "site@example.com" };   // port 1: nobody answers there

    private static Dictionary<string, EmailMessage> All(string name = Name, string body = "Road crew 2 is past the deadline.", string link = Link) => new()
    {
        ["code"] = Emails.SignUpCode("482913"),
        ["known"] = Emails.AlreadyAnAccount(Site),
        ["reset"] = Emails.ResetPassword(name, link),
        ["ready"] = Emails.StaffAccountReady(name, "Supervisor, Irbid", "lina@example.com", link, Site),
        ["changed"] = Emails.PasswordChanged(name, new DateTime(2026, 12, 29, 9, 10, 0, DateTimeKind.Utc), Site),
        ["staff"] = Emails.StaffMessage("A job is late", name, "RN-2026-0015", body, $"{Site}/admin/notifications"),
    };

    public static TheoryData<string> Kinds => new(All().Keys);

    /// <summary>The email as a mail app gets it: written out and read again.</summary>
    private static MimeMessage Arrived(EmailMessage email)
    {
        using var sent = SmtpEmailService.Write(Smtp, "lina@example.com", email);
        var bytes = new MemoryStream();
        sent.WriteTo(bytes);
        bytes.Position = 0;
        return MimeMessage.Load(bytes);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Html_and_plain_text_go_together_and_the_pictures_are_inside(string kind)
    {
        using var email = Arrived(All()[kind]);
        Assert.IsType<MultipartAlternative>(email.Body);
        Assert.StartsWith("<!DOCTYPE html>", email.HtmlBody);
        Assert.Contains("RoadNa JO", email.TextBody);
        Assert.DoesNotContain("<", email.TextBody);
        Assert.DoesNotContain("{{", email.HtmlBody + email.TextBody);

        var asked = Regex.Matches(email.HtmlBody!, "src=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(2, asked.Count);
        var inside = email.BodyParts.OfType<MimePart>().Where(p => p.ContentType.IsMimeType("image", "png")).ToList();
        Assert.Equal(asked, inside.Select(p => $"cid:{p.ContentId}"));                       // the logo and the person, nothing from the site
        Assert.All(inside, p => Assert.False(p.IsAttachment));
        Assert.DoesNotContain("url(", email.HtmlBody);
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("ready")]
    [InlineData("changed")]
    [InlineData("staff")]
    public void A_value_with_html_shows_as_text(string kind)
    {
        const string evil = "<b>Ali</b> \"&\" {{content}} {0}", link = "https://roadna.example/x?a=1&b=\"><script>alert(1)</script>";
        var email = All(evil, evil, link)[kind];
        Assert.Contains("&lt;b&gt;Ali&lt;/b&gt; &quot;&amp;&quot; {{content}} {0}", email.Html);
        Assert.DoesNotContain("<b>Ali", email.Html);
        Assert.DoesNotContain("<script", email.Html);
        Assert.Contains($"Hello {evil},", email.Text);                                      // the plain text shows what was written
    }

    [Fact]
    public void The_times_come_from_the_code()
    {
        var all = All();
        Assert.Contains($"<b>{SignUpCodeService.Minutes} minutes</b>", all["code"].Html);
        Assert.Equal(("30 minutes", "3 days"), (LinkTimes.Words(LinkTimes.Reset), LinkTimes.Words(LinkTimes.First)));
        Assert.Contains("<b>30 minutes</b>, one time", all["reset"].Html);
        Assert.Contains("It works for 30 minutes, one time", all["reset"].Text);
        Assert.Contains("<b>3 days</b>, one time", all["ready"].Html);
        Assert.Contains("The button works for 3 days, one time", all["ready"].Text);
        Assert.DoesNotContain("30 minutes", all["ready"].Html + all["ready"].Text);
        Assert.Contains("Tuesday 29 December 2026, 12:10 pm, Jordan time", all["changed"].Text);
    }

    [Theory]
    [InlineData(90, "90 minutes")]
    [InlineData(24 * 60, "24 hours")]
    [InlineData(7 * 24 * 60, "7 days")]
    public void A_time_is_said_in_words(int minutes, string words) => Assert.Equal(words, LinkTimes.Words(TimeSpan.FromMinutes(minutes)));

    [Fact]
    public void The_two_answers_of_sign_up_are_about_the_same_size()
    {
        static long Size(EmailMessage email) { using var written = SmtpEmailService.Write(Smtp, "lina@example.com", email); var bytes = new MemoryStream(); written.WriteTo(bytes); return bytes.Length; }
        var (code, known) = (Size(All()["code"]), Size(All()["known"]));
        Assert.Equal(All()["code"].Pictures, All()["known"].Pictures);
        Assert.InRange((double)known / code, 0.97, 1.03);
    }

    [Theory]
    [InlineData("lina@example.com", "Development")]
    [InlineData("lina@example.com", "Production")]
    [InlineData("lina@roadna.test", "Development")]
    [InlineData("lina@roadna.test", "Production")]
    public async Task With_real_email_on_no_code_and_no_link_stands_in_the_log(string to, string environment)
    {
        var log = new Notebook<SmtpEmailService>();
        var smtp = new SmtpEmailService(Options.Create(Smtp), new Host(environment), log);
        await Task.WhenAll(All().Values.Select(async email =>   // together: each one waits for a mail server that is not there
        {
            await smtp.SendAsync(to, email);
            Assert.Equal(to.EndsWith(".test") && environment == "Development", await smtp.SendSecretAsync(to, email));
        }));
        var written = string.Join('\n', log.Lines);
        Assert.NotEmpty(written);
        Assert.DoesNotContain("482913", written);
        Assert.DoesNotContain("CfDJ8", written);
        Assert.DoesNotContain("http", written);
    }

    [Fact]
    public async Task With_email_off_the_log_gets_the_plain_text_and_a_code_only_in_development()
    {
        var log = new Notebook<LogEmailService>();
        await new LogEmailService(log, new Host("Production")).SendAsync("lina@example.com", All()["reset"]);
        Assert.Contains(Link, Assert.Single(log.Lines));
        Assert.DoesNotContain("<", log.Lines[0]);
        Assert.False(await new LogEmailService(log, new Host("Production")).SendSecretAsync("lina@example.com", All()["code"]));
        Assert.Single(log.Lines);
        Assert.True(await new LogEmailService(log, new Host("Development")).SendSecretAsync("lina@example.com", All()["code"]));
        Assert.Contains("482913", log.Lines[1]);
    }

    [Fact]
    public void An_email_written_into_a_log_by_mistake_shows_only_its_subject() => Assert.Equal("Reset your RoadNa password", $"{All()["reset"]}");

    private sealed class Notebook<T> : ILogger<T>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> words) { lock (Lines) Lines.Add($"{words(state, error)} {error}"); }
    }

    private sealed class Host(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
