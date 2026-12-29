using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace RoadNa.Web.Services.Email;

/// <summary>A link inside a sentence. In the plain text it reads "Log in: https://...".</summary>
public sealed record EmailLink(string Words, string Url, bool Strong = false);

/// <summary>
/// The one look of all our emails: Layout/layout.html, and the parts that can stand in it. Each part is written once and gives the HTML and the plain text together.
/// Mail apps read only styles that stand on the element itself, so here they do.
/// Words are given as $"..." (FormattableString): what the code wrote may hold a tag such as &lt;b&gt;, and every value put into it is encoded. A name like &lt;b&gt;Ali&lt;/b&gt; shows as text.
/// </summary>
/// <param name="preview">The line a mail app shows beside the subject.</param>
public sealed partial class EmailPage(string title, string preview, EmailPerson person)
{
    private const string Font = "font-family:Inter,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;";
    private const string Ink = "#12201f", Grey = "#536260", Teal = "#00626a", White = "#ffffff";

    private readonly List<string> html = [], text = [title];

    [GeneratedRegex(@"\{\{([a-z-]+)\}\}")] private static partial Regex Place();
    [GeneratedRegex("<[^>]*>")] private static partial Regex Tag();

    /// <summary>A normal sentence.</summary>
    public EmailPage Say(FormattableString words) => Add(Paragraph("t", "0 0 16px", 17, "1.55", Ink, Html(words)), Text(words));

    /// <summary>The grey words at the end.</summary>
    public EmailPage Note(FormattableString words) => Add(Paragraph("m", "0 0 8px", 15, "1.5", Grey, Html(words)), Text(words));

    /// <summary>The code of sign up, big.</summary>
    public EmailPage Code(string code) => Add(
        $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:4px 0 22px;"><tr><td class="box code" align="center" bgcolor="#dcefef" style="padding:24px 8px;border-radius:20px;{Font}font-size:46px;font-weight:700;line-height:52px;letter-spacing:8px;color:#0a5960;">{Encode(code)}</td></tr></table>""",
        code);

    /// <summary>A grey box with the one thing the email is about.</summary>
    public EmailPage Box(string label, string main, string? below = null) => Add(BoxOf(
        Paragraph("m", "0", 15, "1.5", Grey, Encode(label)) + Paragraph("t", "4px 0 0", 19, "1.5", Ink, Encode(main), 600)
        + (below is null ? "" : Paragraph("m", "4px 0 0", 15, "1.5", Grey, Encode(below)))), below is null ? [label, main] : [label, main, below]);

    /// <summary>The same box for a longer message: the report number is the strong part.</summary>
    public EmailPage Message(string reference, string body) => Add(BoxOf(
        Paragraph("m", "0", 15, "1.5", Grey, Encode(reference), 600) + Paragraph("t", "4px 0 0", 18, "1.5", Ink, Encode(body), 500)), reference, body);

    /// <summary>The yellow button.</summary>
    /// <param name="copy">Also show the address, for a mail app where the button does not work.</param>
    public EmailPage Button(string words, string url, bool copy = false)
    {
        Add($"""<table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:8px 0 24px;"><tr><td align="center" bgcolor="#ffc95c" style="border-radius:16px;"><a href="{Encode(url)}" style="display:inline-block;padding:18px 30px;{Font}font-size:18px;font-weight:600;line-height:22px;color:#241400;text-decoration:none;border-radius:16px;">{Encode(words)}</a></td></tr></table>""",
            $"{words}: {url}");
        if (copy) html.Add(Paragraph("m", "0 0 16px", 14, "1.5", Grey, $"""The button does not work? Copy this address into your browser:<br><a class="a" href="{Encode(url)}" style="color:{Teal};word-break:break-all;">{Encode(url)}</a>"""));
        return this;
    }

    /// <summary>Ends the email. <paramref name="why"/>: the last line, why this person gets it.</summary>
    public EmailMessage Finish(string subject, FormattableString why)
    {
        var parts = new Dictionary<string, string>
        {
            ["title"] = Encode(title), ["preview"] = Encode(preview), ["logo"] = EmailFiles.ContentId(EmailFiles.Logo), ["person"] = EmailFiles.ContentId(person.Picture),
            ["person-width"] = $"{person.Width}", ["person-cell"] = $"{person.Width + 16}", ["content"] = string.Concat(html), ["why"] = Html(why, White),
        };
        // One pass: a value that itself holds {{...}} stays as it is.
        return new EmailMessage(subject, $"{string.Join("\n\n", text)}\n\n--\n\nRoadNa JO\n{Text(why)}\n", Place().Replace(EmailFiles.Layout, m => parts[m.Groups[1].Value]), [EmailFiles.Logo, person.Picture]);
    }

    private EmailPage Add(string part, params string[] lines)
    {
        html.Add(part);
        text.AddRange(lines);
        return this;
    }

    private static string Paragraph(string look, string margin, int size, string line, string colour, string words, int weight = 400) =>
        $"""<p class="{look}" style="margin:{margin};{Font}font-size:{size}px;line-height:{line};color:{colour};font-weight:{weight};word-break:break-word;">{words}</p>""";

    private static string BoxOf(string inside) =>
        $"""<table role="presentation" class="box" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#f1f5f5" style="margin:4px 0 22px;border-radius:20px;"><tr><td style="padding:20px 24px;">{inside}</td></tr></table>""";

    private static string Html(FormattableString words, string link = Teal) => Fill(words.Format, words, value => value is EmailLink a
        ? $"""<a{(link == Teal ? " class=\"a\"" : "")} href="{Encode(a.Url)}" style="color:{link};{(a.Strong ? "font-weight:600;" : "")}">{Encode(a.Words)}</a>"""
        : Encode(Plain(value)));

    private static string Text(FormattableString words) => Fill(Tag().Replace(words.Format, ""), words, value => value is EmailLink a ? $"{a.Words}: {a.Url}" : Plain(value));

    private static string Fill(string format, FormattableString words, Func<object?, string> show) =>
        string.Format(CultureInfo.InvariantCulture, format, words.GetArguments().Select(show).ToArray<object>());

    private static string Plain(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
