using Microsoft.AspNetCore.Html;

namespace RoadNa.Web.Infrastructure;

/// <summary>Small helpers for views.</summary>
public static class Ui
{
    /// <summary>An icon from the sprite in _Icons, e.g. <c>@Ui.Icon("i-star")</c>. A report icon also gets the class that colours it.</summary>
    public static IHtmlContent Icon(string name, int size = 16) =>
        new HtmlString($"<svg class=\"{(name.StartsWith("i-report-", StringComparison.Ordinal) ? "icon ri" : "icon")}\" width=\"{size}\" height=\"{size}\" aria-hidden=\"true\" focusable=\"false\"><use href=\"#{name}\"/></svg>");

    // The road icons of the drawing 06-11-SiteIcons, on a 64 x 64 board.
    private static readonly Dictionary<string, string> Roads = new()
    {
        ["fixed"] = "M10 34L25 49L54 17",
        ["send"] = "M32 54V12M12 31L32 11L52 31",
        ["place"] = "M32 57C32 57 51 41 51 26A19 19 0 0 0 13 26C13 41 32 57 32 57",
        ["home"] = "M10 31L32 11L54 31M16 28V53H48V28",
        ["again"] = "M53 32A21 21 0 1 1 46 16.500M46 7V17H36",
        ["thanks"] = "M32 53S9 40 9 24A11.500 11.500 0 0 1 32 19A11.500 11.500 0 0 1 55 24C55 40 32 53 32 53",
        ["stop"] = "M15 15L49 49M49 15L15 49",
        ["find"] = "M46 27A18 18 0 1 1 10 27A18 18 0 0 1 46 27M41 41L55 55",
    };

    /// <summary>
    /// A big icon drawn as a road: fixed, send, place, home, again, thanks, stop or find. Only for big moments (a report sent, a job done,
    /// an empty page); menus and buttons keep <see cref="Icon"/>. It draws itself once (css/base.css).
    /// </summary>
    public static IHtmlContent RoadIcon(string name, int size = 84) =>
        new HtmlString($"<svg class=\"road-icon road-icon--{name}\" width=\"{size}\" height=\"{size}\" viewBox=\"0 0 64 64\" aria-hidden=\"true\" focusable=\"false\"><path class=\"road-icon__road\" pathLength=\"100\" d=\"{Roads[name]}\"/><path class=\"road-icon__lane\" d=\"{Roads[name]}\"/></svg>");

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
