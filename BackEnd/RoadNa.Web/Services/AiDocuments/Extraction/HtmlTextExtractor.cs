using System.Net;
using System.Text.RegularExpressions;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.AiDocuments.Extraction;

/// <summary>Web pages: scripts and styles are thrown away, tags become line breaks, entities are decoded. Nothing is ever run.</summary>
public sealed partial class HtmlTextExtractor : ITextExtractor
{
    public bool Handles(string extension) => extension is ".html" or ".htm";

    public Result<string> Extract(byte[] content)
    {
        var decoded = PlainTextExtractor.Decode(content);
        if (!decoded.Succeeded) return decoded;

        var html = decoded.Value;
        html = HiddenBlocks().Replace(html, " ");
        html = Comments().Replace(html, " ");
        html = BlockTags().Replace(html, "\n");
        html = AnyTag().Replace(html, "");
        return Result<string>.Ok(WebUtility.HtmlDecode(html));
    }

    [GeneratedRegex(@"<(script|style|noscript|template)\b.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HiddenBlocks();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"</?(p|div|br|li|ul|ol|tr|table|h[1-6]|section|article|header|footer|blockquote|pre)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockTags();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex AnyTag();
}
