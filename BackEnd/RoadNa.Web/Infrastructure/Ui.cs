using Microsoft.AspNetCore.Html;

namespace RoadNa.Web.Infrastructure;

/// <summary>Small helpers for views.</summary>
public static class Ui
{
    /// <summary>An icon from the sprite in _Icons, e.g. <c>@Ui.Icon("i-star")</c>. A report icon also gets the class that colours it.</summary>
    public static IHtmlContent Icon(string name, int size = 16) =>
        new HtmlString($"<svg class=\"{(name.StartsWith("i-report-", StringComparison.Ordinal) ? "icon ri" : "icon")}\" width=\"{size}\" height=\"{size}\" aria-hidden=\"true\" focusable=\"false\"><use href=\"#{name}\"/></svg>");

    /// <summary>An SVG &lt;text&gt; (Razor treats a literal text tag inside code as its own directive, so charts use this).</summary>
    public static IHtmlContent SvgText(double x, double y, string text) =>
        new HtmlString($"<text x=\"{x.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}\" y=\"{y.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}\">{System.Net.WebUtility.HtmlEncode(text)}</text>");

    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new(System.Text.Json.JsonSerializerDefaults.Web);

    /// <summary>
    /// Data for a page script: <c>&lt;script type="application/json" id="page-data"&gt;@Ui.Json(model)&lt;/script&gt;</c>.
    /// The default encoder turns &lt; and &gt; into escapes, so the data can never close the script tag.
    /// </summary>
    public static IHtmlContent Json(object value) => new HtmlString(System.Text.Json.JsonSerializer.Serialize(value, JsonOptions));
}
