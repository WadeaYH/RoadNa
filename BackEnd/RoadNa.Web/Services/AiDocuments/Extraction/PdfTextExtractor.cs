using System.Text;
using RoadNa.Web.Services.Common;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace RoadNa.Web.Services.AiDocuments.Extraction;

/// <summary>PDF files with a text layer (PdfPig). A scanned PDF is only pictures of pages; it has no text and is refused.</summary>
public sealed class PdfTextExtractor : ITextExtractor
{
    private const int MaxPages = 1000;

    public bool Handles(string extension) => extension == ".pdf";

    public Result<string> Extract(byte[] content)
    {
        try
        {
            using var pdf = PdfDocument.Open(content);
            if (pdf.NumberOfPages > MaxPages) return Result<string>.Fail($"has {pdf.NumberOfPages} pages; the limit is {MaxPages}");

            var text = new StringBuilder();
            foreach (var page in pdf.GetPages()) text.AppendLine(ContentOrderTextExtractor.GetText(page)).AppendLine();

            if (string.IsNullOrWhiteSpace(text.ToString()))
                return Result<string>.Fail("has no text in it: it looks like a scan (pictures of pages). Use a PDF that was saved from a document, or type the text in");
            return Result<string>.Ok(text.ToString());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Result<string>.Fail("could not be opened as a PDF (it may be damaged or protected with a password)");
        }
    }
}
