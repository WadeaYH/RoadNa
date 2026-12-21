using System.Text.RegularExpressions;
using RoadNa.Web.Services.AiDocuments.Extraction;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.AiDocuments;

/// <summary>Takes the text out of an uploaded file, or says clearly why it cannot. Never runs or opens anything but the bytes.</summary>
public interface IDocumentTextReader
{
    /// <summary>The cleaned text, or a message that names the file and the reason. Nothing is ever skipped silently.</summary>
    Result<string> Read(string fileName, byte[] content);
}

public sealed partial class DocumentTextReader(IEnumerable<ITextExtractor> extractors) : IDocumentTextReader
{
    /// <summary>The most text one document may hold. More than this is too much for the AI to search well; split the file.</summary>
    public const int MaxCharacters = 600_000;

    /// <summary>The first bytes of files that are not text. A signature of plain letters ("MZ", "BM"...) counts only when the file also holds a zero byte, which text never does.</summary>
    private sealed record Signature(byte[] Start, string Kind, bool LettersOnly = false);

    private static readonly Signature[] Signatures =
    [
        new([0x4D, 0x5A], "a Windows program (executable)", LettersOnly: true),
        new([0x7F, 0x45, 0x4C, 0x46], "a program (executable)"),
        new([0xCF, 0xFA, 0xED, 0xFE], "a program (executable)"),
        new([0xCA, 0xFE, 0xBA, 0xBE], "a program (executable)"),
        new([0x89, 0x50, 0x4E, 0x47], "an image"),
        new([0xFF, 0xD8, 0xFF], "an image"),
        new([0x47, 0x49, 0x46, 0x38], "an image"),
        new([0x42, 0x4D], "an image", LettersOnly: true),
        new([0x49, 0x49, 0x2A, 0x00], "an image"),
        new([0x4D, 0x4D, 0x00, 0x2A], "an image"),
        new([0x52, 0x49, 0x46, 0x46], "an image, sound or video"),
        new([0x1F, 0x8B], "a compressed archive"),
        new([0x37, 0x7A, 0xBC, 0xAF], "a compressed archive"),
        new([0x52, 0x61, 0x72, 0x21], "a compressed archive"),
        new([0x42, 0x5A, 0x68], "a compressed archive", LettersOnly: true),
        new([0xFD, 0x37, 0x7A, 0x58, 0x5A], "a compressed archive"),
        new([0x49, 0x44, 0x33], "an audio file", LettersOnly: true),
        new([0x4F, 0x67, 0x67, 0x53], "an audio file"),
        new([0x66, 0x4C, 0x61, 0x43], "an audio file"),
        new([0x1A, 0x45, 0xDF, 0xA3], "a video file"),
    ];

    private static readonly byte[] OldOfficeStart = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly byte[] ZipStart = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] PdfStart = [0x25, 0x50, 0x44, 0x46];

    private static readonly Dictionary<string, string> OldFormats = new()
    {
        [".doc"] = "an old Word file. Open it in Word and save it as .docx, then upload that",
        [".xls"] = "an old Excel file. Open it in Excel and save it as .xlsx, then upload that",
        [".ppt"] = "an old PowerPoint file. Open it in PowerPoint and save it as .pptx, then upload that",
        [".rtf"] = "a Rich Text file. Open it in Word and save it as .docx or .txt, then upload that",
        [".odt"] = "an OpenDocument file. Save it as .docx or .pdf from your office program, then upload that",
        [".ods"] = "an OpenDocument file. Save it as .xlsx or .csv, then upload that",
        [".odp"] = "an OpenDocument file. Save it as .pptx or .pdf, then upload that",
        [".pages"] = "an Apple Pages file. Export it as .docx or .pdf, then upload that",
    };

    public Result<string> Read(string fileName, byte[] content)
    {
        var name = $"\"{Path.GetFileName(fileName)}\"";
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        if (content.Length == 0) return Fail(name, "is empty");
        if (OldFormats.TryGetValue(extension, out var old)) return Fail(name, $"is {old}");

        // What the file really is comes from its first bytes; the extension and the type the browser sent can lie.
        var hasZeroByte = content.AsSpan(0, Math.Min(content.Length, 4096)).Contains((byte)0);
        var kind = Signatures.FirstOrDefault(s => content.AsSpan().StartsWith(s.Start) && (!s.LettersOnly || hasZeroByte))?.Kind;
        if (kind is not null) return Fail(name, $"is {kind}. The AI reads text only, so this file cannot be used. Upload the text of it instead (a .txt, .md, .docx or .pdf file, or paste the text)");

        var isOldOffice = content.AsSpan().StartsWith(OldOfficeStart);
        if (isOldOffice) return Fail(name, "is an old Office file (.doc, .xls or .ppt). Save it in the new format (.docx, .xlsx or .pptx) and upload that");

        var isZip = content.AsSpan().StartsWith(ZipStart);
        var isPdf = content.AsSpan().StartsWith(PdfStart);
        var extractor = extractors.FirstOrDefault(e => e.Handles(extension));

        if (isZip && extractor is not (DocxTextExtractor or PptxTextExtractor or XlsxTextExtractor))
            return Fail(name, "is a compressed archive (zip). Upload the files inside it one by one");
        if (isPdf && extractor is not PdfTextExtractor) return Fail(name, "is a PDF file with the wrong name ending. Rename it to end with .pdf and upload it again");
        if (extractor is PdfTextExtractor && !isPdf) return Fail(name, "is not a real PDF file");
        if (extractor is DocxTextExtractor or PptxTextExtractor or XlsxTextExtractor && !isZip) return Fail(name, $"is not a real {extension} file");

        // An unknown ending (.conf, .sql, no ending at all) is accepted only when the bytes are plain text.
        var read = (extractor ?? new PlainTextExtractor()).Extract(content);
        if (!read.Succeeded) return Fail(name, extractor is null ? $"has an unknown type ({(extension == "" ? "no ending" : extension)}) and {read.Error}" : read.Error);

        var text = Clean(read.Value);
        if (text.Length < 3 || !text.Any(char.IsLetterOrDigit)) return Fail(name, "has no readable text in it");
        if (text.Length > MaxCharacters)
            return Fail(name, $"has {text.Length:N0} characters of text; one document may have up to {MaxCharacters:N0}. Split it into smaller documents");
        return Result<string>.Ok(text);
    }

    /// <summary>Plain line endings, no control characters, no more than one blank line in a row, no trailing spaces.</summary>
    public static string Clean(string text)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u00A0', ' ');
        text = ControlCharacters().Replace(text, "");
        text = TrailingSpaces().Replace(text, "");
        text = ManyBlankLines().Replace(text, "\n\n");
        return text.Trim();
    }

    private static Result<string> Fail(string name, string reason) => Result<string>.Fail($"{name} {reason}.");

    [GeneratedRegex(@"[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F]")]
    private static partial Regex ControlCharacters();

    [GeneratedRegex(@"[ \t]+\n")]
    private static partial Regex TrailingSpaces();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ManyBlankLines();
}
