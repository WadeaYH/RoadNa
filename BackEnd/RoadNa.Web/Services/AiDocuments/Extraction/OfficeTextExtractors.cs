using System.Text;
using System.Xml;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.AiDocuments.Extraction;

/// <summary>Word documents (.docx): the text of every paragraph; table cells are separated with " | ".</summary>
public sealed class DocxTextExtractor : ITextExtractor
{
    public bool Handles(string extension) => extension == ".docx";

    public Result<string> Extract(byte[] content) => OfficeFile.Read(content, "word/document.xml", "a Word (.docx) file", zip =>
    {
        var text = new StringBuilder();
        using var xml = zip.Open("word/document.xml")!;
        var inWords = false;                                                               // inside <w:t>, the words
        while (xml.Read())
        {
            if (xml.NodeType == XmlNodeType.Element)
            {
                if (xml.LocalName == "t") inWords = !xml.IsEmptyElement;
                else if (xml.LocalName is "tab") text.Append('\t');
                else if (xml.LocalName is "br" or "cr") text.Append('\n');
            }
            else if (xml.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace)
            {
                if (inWords) text.Append(xml.Value);
            }
            else if (xml.NodeType == XmlNodeType.EndElement)
            {
                if (xml.LocalName == "t") inWords = false;
                else if (xml.LocalName == "p") text.Append('\n');                          // w:p, a paragraph
                else if (xml.LocalName == "tc") text.Append(" | ");                        // w:tc, a table cell
            }
        }
        return text.ToString();
    });
}

/// <summary>PowerPoint files (.pptx): the text of each slide in order, under a "Slide N" heading.</summary>
public sealed class PptxTextExtractor : ITextExtractor
{
    public bool Handles(string extension) => extension == ".pptx";

    public Result<string> Extract(byte[] content) => OfficeFile.Read(content, "ppt/presentation.xml", "a PowerPoint (.pptx) file", zip =>
    {
        var slides = zip.Names("ppt/slides/slide").OrderBy(OfficeFile.NumberIn).ToList();
        var text = new StringBuilder();
        foreach (var (slide, index) in slides.Select((s, i) => (s, i + 1)))
        {
            text.Append("\n# Slide ").Append(index).Append("\n\n");
            using var xml = zip.Open(slide)!;
            var inWords = false;                                                           // inside <a:t>
            while (xml.Read())
            {
                if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "t") inWords = !xml.IsEmptyElement;
                else if (xml.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace) { if (inWords) text.Append(xml.Value); }
                else if (xml.NodeType == XmlNodeType.EndElement)
                {
                    if (xml.LocalName == "t") inWords = false;
                    else if (xml.LocalName == "p") text.Append('\n');                      // a:p, a paragraph
                }
            }
        }
        return text.ToString();
    });
}

/// <summary>Excel files (.xlsx): every sheet, one line per row, cells separated with " | ". Values are read as shown (formulas give their last result).</summary>
public sealed class XlsxTextExtractor : ITextExtractor
{
    public bool Handles(string extension) => extension == ".xlsx";

    public Result<string> Extract(byte[] content) => OfficeFile.Read(content, "xl/workbook.xml", "an Excel (.xlsx) file", zip =>
    {
        var shared = ReadSharedStrings(zip);
        var text = new StringBuilder();
        foreach (var sheet in zip.Names("xl/worksheets/sheet").OrderBy(OfficeFile.NumberIn))
        {
            text.Append("\n# Sheet ").Append(OfficeFile.NumberIn(sheet)).Append("\n\n");
            using var xml = zip.Open(sheet)!;
            var cells = new List<string>();
            string? kind = null;                 // the cell's type: "s" = a shared string, "inlineStr" = text written in the cell
            string? reading = null;              // "v" (the value) or "t" (inline text) while inside it
            var value = new StringBuilder();
            while (xml.Read())
            {
                if (xml.NodeType == XmlNodeType.Element)
                {
                    if (xml.LocalName == "c") kind = xml.GetAttribute("t");
                    else if (xml.LocalName is "v" or "t" && !xml.IsEmptyElement) { reading = xml.LocalName; value.Clear(); }
                }
                else if (xml.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace)
                {
                    if (reading is not null) value.Append(xml.Value);
                }
                else if (xml.NodeType == XmlNodeType.EndElement)
                {
                    if (xml.LocalName == reading)
                    {
                        var shown = value.ToString();
                        cells.Add(reading == "v" && kind == "s" && int.TryParse(shown, out var at) && at >= 0 && at < shared.Count ? shared[at] : shown);
                        reading = null;
                    }
                    else if (xml.LocalName == "row")
                    {
                        if (cells.Count > 0) text.AppendJoin(" | ", cells).Append('\n');
                        cells.Clear();
                    }
                }
            }
        }
        return text.ToString();
    });

    private static List<string> ReadSharedStrings(OpenXmlZip zip)
    {
        var strings = new List<string>();
        using var xml = zip.Open("xl/sharedStrings.xml");
        if (xml is null) return strings;
        var current = new StringBuilder();
        var inWords = false;                     // inside <t>; the phonetic hint <rPh><t> of East Asian text is part of it, which is harmless
        while (xml.Read())
        {
            if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "t") inWords = !xml.IsEmptyElement;
            else if (xml.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace) { if (inWords) current.Append(xml.Value); }
            else if (xml.NodeType == XmlNodeType.EndElement)
            {
                if (xml.LocalName == "t") inWords = false;
                else if (xml.LocalName == "si") { strings.Add(current.ToString()); current.Clear(); }
            }
        }
        return strings;
    }
}

/// <summary>What the three Office readers share: open the zip, check it really is that kind of file, turn any failure into a short reason.</summary>
internal static class OfficeFile
{
    public static Result<string> Read(byte[] content, string mustContain, string kindName, Func<OpenXmlZip, string> read)
    {
        using var zip = OpenXmlZip.TryOpen(content);
        if (zip is null || !zip.Has(mustContain)) return Result<string>.Fail($"is not {kindName} (or it is damaged)");
        try
        {
            return Result<string>.Ok(read(zip));
        }
        catch (Exception ex) when (ex is XmlException or InvalidDataException or IOException)
        {
            return Result<string>.Fail($"could not be read as {kindName} (it may be damaged)");
        }
    }

    /// <summary>The number in a part name: "ppt/slides/slide12.xml" gives 12 (so slide 10 comes after slide 9).</summary>
    public static int NumberIn(string path)
    {
        var digits = new string(Path.GetFileNameWithoutExtension(path).Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out var n) ? n : 0;
    }
}
