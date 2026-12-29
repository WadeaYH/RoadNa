using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Contact;
using RoadNa.Web.Services.Email;

namespace RoadNa.Tests.Services;

/// <summary>A letter from the Contact us page: checked, counted, sent as one email, and written down nowhere.</summary>
public class ContactTests
{
    private sealed class Outbox : IEmailService
    {
        public List<(string To, string ReplyTo, string Subject, string Body)> Sent { get; } = [];
        public bool Fails { get; set; }
        public Task SendAsync(string to, EmailMessage message) => throw new NotSupportedException();
        public Task<bool> SendSecretAsync(string to, EmailMessage message) => throw new NotSupportedException();
        public Task<bool> SendLetterAsync(string to, string replyTo, string subject, string body)
        {
            if (!Fails) Sent.Add((to, replyTo, subject, body));
            return Task.FromResult(!Fails);
        }
    }

    private sealed class Notebook<T> : ILogger<T>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> words) => Lines.Add($"{words(state, error)} {error}");
    }

    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private const string Owner = "owner@example.com", Visitor = "203.0.113.7";
    private readonly Outbox mail = new();
    private readonly ContactOptions options = new() { To = Owner };
    private readonly FixedClock clock = new(new DateTime(2026, 12, 29, 9, 0, 0));
    private readonly LetterLimits limits;

    public ContactTests() => limits = new LetterLimits(clock);

    private static readonly Letter Good = new("website", "Lina Omari", "lina@example.com", null, "The map is very slow on my phone.");
    private Task<LetterAnswer> SendAsync(Letter letter, string visitor = Visitor) => new ContactService(mail, Options.Create(options), limits).SendAsync(letter, visitor);

    [Fact]
    public async Task A_letter_goes_to_the_owner_and_the_visitor_is_only_the_reply_address()
    {
        Assert.Equal(new LetterAnswer(true), await SendAsync(Good));
        var (to, replyTo, subject, body) = Assert.Single(mail.Sent);
        Assert.Equal((Owner, "lina@example.com", "RoadNa letter: The website"), (to, replyTo, subject));
        Assert.Contains("Lina Omari", body);
        Assert.Contains("The map is very slow on my phone.", body);

        using var email = SmtpEmailService.Write(new SmtpOptions { From = "site@example.com", FromName = "RoadNa JO" }, to, subject, body, replyTo);
        Assert.Equal(("site@example.com", Owner, "lina@example.com"), (email.From.Mailboxes.Single().Address, email.To.Mailboxes.Single().Address, email.ReplyTo.Mailboxes.Single().Address));
        Assert.Null(email.Sender);
        Assert.Equal((body, (string?)null), (email.TextBody.ReplaceLineEndings("\n"), email.HtmlBody));   // a letter stays plain text
    }

    [Theory]
    [InlineData(null, "Lina", "lina@example.com", null, "A long enough text", "kind")]
    [InlineData("spam", "Lina", "lina@example.com", null, "A long enough text", "kind")]
    [InlineData("street", "Lina", "lina@example.com", null, "A long enough text", "kind")]
    [InlineData("other", "", "lina@example.com", null, "A long enough text", "name")]
    [InlineData("other", "Lina\r\nBcc: all@example.com", "lina@example.com", null, "A long enough text", "name")]
    [InlineData("other", "Lina\u2028Omari", "lina@example.com", null, "A long enough text", "name")]
    [InlineData("other", "Lina", "", null, "A long enough text", "email")]
    [InlineData("other", "Lina", "lina", null, "A long enough text", "email")]
    [InlineData("other", "Lina", "lina@example", null, "A long enough text", "email")]
    [InlineData("other", "Lina", "lina@example.", null, "A long enough text", "email")]
    [InlineData("other", "Lina", "Lina <lina@example.com>", null, "A long enough text", "email")]
    [InlineData("other", "Lina", "lina@example.com,all@example.com", null, "A long enough text", "email")]
    [InlineData("other", "Lina", "lina@example.com\r\nBcc: all@example.com", null, "A long enough text", "email")]
    [InlineData("report", "Lina", "lina@example.com", null, "A long enough text", "extra")]
    [InlineData("city", "Lina", "lina@example.com", "Salt\nAmman", "A long enough text", "extra")]
    [InlineData("other", "Lina", "lina@example.com", null, "Short", "message")]
    [InlineData("other", "Lina", "lina@example.com", null, null, "message")]
    public async Task A_wrong_field_is_named_and_nothing_is_sent(string? kind, string? name, string? email, string? extra, string? message, string field)
    {
        var answer = await SendAsync(new Letter(kind, name, email, extra, message));
        Assert.Equal((false, field), (answer.Sent, answer.Field));
        Assert.False(string.IsNullOrWhiteSpace(answer.Error));
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task The_longest_texts_pass_and_one_more_letter_does_not()
    {
        string A(int n) => new('a', n);
        Assert.True((await SendAsync(Good with { Kind = "city", Name = A(80), Extra = A(120), Message = A(1000) })).Sent);
        Assert.Equal("name", (await SendAsync(Good with { Name = A(81) })).Field);
        Assert.Equal("extra", (await SendAsync(Good with { Kind = "city", Extra = A(121) })).Field);
        Assert.Equal("message", (await SendAsync(Good with { Message = A(1001) })).Field);
        Assert.Equal("email", (await SendAsync(Good with { Email = A(190) + "@example.com" })).Field);
        // A browser sends a new line as two characters; the page counts it as one.
        Assert.True((await SendAsync(Good with { Message = string.Concat(Enumerable.Repeat("a\r\n", 499)) + "ab" })).Sent);
    }

    [Fact]
    public async Task Arabic_letters_are_welcome()
    {
        Assert.True((await SendAsync(Good with { Name = "لينا العمري", Message = "الخريطة بطيئة جدا على هاتفي." })).Sent);
        Assert.Contains("الخريطة بطيئة", mail.Sent[0].Body);
    }

    [Fact]
    public async Task The_answer_never_depends_on_the_report_number()
    {
        var one = await SendAsync(Good with { Kind = "report", Extra = "RN-2026-0001" });
        var other = await SendAsync(Good with { Kind = "report", Extra = "RN-1999-9999" });
        Assert.Equal(one, other);
        Assert.Contains("RN-1999-9999", mail.Sent[1].Body);
        Assert.Contains("not checked", mail.Sent[1].Body);
    }

    [Fact]
    public async Task The_trap_sends_nothing_and_does_not_say_sent()
    {
        var answer = await SendAsync(Good with { Trap = "https://example.com" });
        Assert.Equal(new LetterAnswer(false, ContactService.NotSent), answer);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task Sent_is_only_said_when_it_was_sent()
    {
        mail.Fails = true;
        Assert.Equal(new LetterAnswer(false, ContactService.NotSent), await SendAsync(Good));
        mail.Fails = false;
        options.To = " ";      // CONTACT_EMAIL_TO is not filled in
        Assert.Equal(new LetterAnswer(false, ContactService.NotSent), await SendAsync(Good));
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task One_visitor_has_five_letters_an_hour_and_a_failed_one_does_not_count()
    {
        mail.Fails = true;
        for (var i = 0; i < 7; i++) Assert.Equal(ContactService.NotSent, (await SendAsync(Good)).Error);
        mail.Fails = false;
        for (var i = 0; i < LetterLimits.AnHour; i++) Assert.True((await SendAsync(Good)).Sent);
        Assert.Equal(LetterLimits.VisitorFull, (await SendAsync(Good)).Error);
        Assert.True((await SendAsync(Good, "203.0.113.8")).Sent);
        clock.Advance(TimeSpan.FromMinutes(61));
        Assert.True((await SendAsync(Good)).Sent);
    }

    [Fact]
    public async Task The_whole_site_has_a_limit_for_a_day()
    {
        for (var i = 0; i < LetterLimits.ADay; i++) Assert.True((await SendAsync(Good, $"198.51.100.{i}")).Sent);
        Assert.Equal(LetterLimits.SiteFull, (await SendAsync(Good, "203.0.113.9")).Error);
        clock.Advance(TimeSpan.FromHours(25));
        Assert.True((await SendAsync(Good, "203.0.113.9")).Sent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Neither_the_letter_nor_an_address_stands_in_the_log(bool emailOn)
    {
        var plain = new Notebook<LogEmailService>();
        var smtp = new Notebook<SmtpEmailService>();
        var off = new LogEmailService(plain, new Host());
        // Port 1 on this computer: nobody answers, so sending fails and the failure is written down.
        var on = new SmtpEmailService(Options.Create(new SmtpOptions { Enabled = true, Host = "127.0.0.1", Port = 1, From = "site@example.com" }), new Host(), smtp);

        Assert.False(await (emailOn ? on : (IEmailService)off).SendLetterAsync(Owner, "lina@example.com", "RoadNa letter: The website", "My secret words"));
        var written = string.Join('\n', plain.Lines.Concat(smtp.Lines));
        Assert.NotEmpty(written);
        Assert.DoesNotContain("@", written);
        Assert.DoesNotContain("secret", written);
    }
}
