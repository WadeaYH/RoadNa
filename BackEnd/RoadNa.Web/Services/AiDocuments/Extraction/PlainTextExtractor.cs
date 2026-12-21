using System.Text;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.AiDocuments.Extraction;

/// <summary>Text files: plain text, Markdown, CSV, JSON, XML, YAML, logs. They are already text, so only the encoding is worked out.</summary>
public sealed class PlainTextExtractor : ITextExtractor
{
    private static readonly string[] Extensions = [".txt", ".md", ".markdown", ".csv", ".tsv", ".json", ".xml", ".yaml", ".yml", ".log", ".ini", ".text"];

    public bool Handles(string extension) => Extensions.Contains(extension);

    public Result<string> Extract(byte[] content) => Decode(content);

    /// <summary>Also used for a file with an unknown extension, after it was checked that it looks like text.</summary>
    public static Result<string> Decode(byte[] content)
    {
        // A byte order mark says UTF-8 or UTF-16 outright; without one the file must be valid UTF-8 (Arabic and English both are).
        if (content.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE })) return Result<string>.Ok(Encoding.Unicode.GetString(content, 2, content.Length - 2));
        if (content.AsSpan().StartsWith(new byte[] { 0xFE, 0xFF })) return Result<string>.Ok(Encoding.BigEndianUnicode.GetString(content, 2, content.Length - 2));
        var start = content.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? 3 : 0;
        if (content.AsSpan(start).Contains((byte)0)) return Result<string>.Fail("contains binary data, so it is not a text file");
        try
        {
            return Result<string>.Ok(new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(content, start, content.Length - start));
        }
        catch (DecoderFallbackException)
        {
            return Result<string>.Fail("is not valid UTF-8 text. Save it as UTF-8 and upload it again");
        }
    }
}
