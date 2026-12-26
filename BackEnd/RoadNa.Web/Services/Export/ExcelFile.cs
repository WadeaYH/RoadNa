using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace RoadNa.Web.Services.Export;

/// <summary>One column of a sheet. <paramref name="Width"/> is in Excel's own unit, about one letter.</summary>
public sealed record ExcelColumn(string Name, double Width);

/// <summary>One sheet: the header row, then the rows. A cell may be text, a number, money (a decimal, shown with two decimals), a <see cref="DateTime"/> (shown as it is given) or null.</summary>
public sealed record ExcelSheet(string Name, IReadOnlyList<ExcelColumn> Columns, IEnumerable<IReadOnlyList<object?>> Rows);

/// <summary>
/// Writes a real .xlsx (a zip of XML parts) without a package: a frozen header row with filter arrows, real dates and numbers.
/// Text is always written as text, so a title that starts with = + - or @ can never run as a formula.
/// </summary>
public static partial class ExcelFile
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Links = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageLinks = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string Types = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
    private const int MaxCellText = 32_767;                       // Excel's own limit for one cell
    private const int Header = 1, Date = 2, QuotedText = 3, Money = 4;       // places in the list of cell styles below

    // The dates use the reader's own short date and time (22), so they sort and filter as dates everywhere.
    private const string Styles = $"""
        <styleSheet xmlns="{Main}"><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf/></cellStyleXfs><cellXfs count="5"><xf/><xf fontId="1" applyFont="1"/><xf numFmtId="22" applyNumberFormat="1"/><xf quotePrefix="1"/><xf numFmtId="4" applyNumberFormat="1"/></cellXfs></styleSheet>
        """;

    public static byte[] Write(params ExcelSheet[] sheets)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var numbers = Enumerable.Range(1, sheets.Length).ToList();
            Part(zip, "[Content_Types].xml", $"""
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="{Types}sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="{Types}styles+xml"/>{string.Concat(numbers.Select(n => $"""<Override PartName="/xl/worksheets/sheet{n}.xml" ContentType="{Types}worksheet+xml"/>"""))}</Types>
                """);
            Part(zip, "_rels/.rels", $"""<Relationships xmlns="{PackageLinks}"><Relationship Id="rId1" Type="{Links}/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            Part(zip, "xl/_rels/workbook.xml.rels", $"""<Relationships xmlns="{PackageLinks}">{string.Concat(numbers.Select(n => $"""<Relationship Id="rId{n}" Type="{Links}/worksheet" Target="worksheets/sheet{n}.xml"/>"""))}<Relationship Id="rId{sheets.Length + 1}" Type="{Links}/styles" Target="styles.xml"/></Relationships>""");
            Part(zip, "xl/styles.xml", Styles);
            using (var x = Open(zip, "xl/workbook.xml"))
            {
                x.WriteStartElement("workbook", Main);
                x.WriteAttributeString("xmlns", "r", null, Links);
                x.WriteStartElement("sheets", Main);
                foreach (var n in numbers)
                {
                    x.WriteStartElement("sheet", Main);
                    x.WriteAttributeString("name", sheets[n - 1].Name);
                    x.WriteAttributeString("sheetId", n.ToString(CultureInfo.InvariantCulture));
                    x.WriteAttributeString("id", Links, $"rId{n}");
                    x.WriteEndElement();
                }
            }
            foreach (var n in numbers)
                using (var x = Open(zip, $"xl/worksheets/sheet{n}.xml")) Sheet(x, sheets[n - 1]);
        }
        return memory.ToArray();
    }

    private static void Sheet(XmlWriter x, ExcelSheet sheet)
    {
        x.WriteStartElement("worksheet", Main);
        x.WriteRaw("""<sheetViews><sheetView workbookViewId="0"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews>""");
        x.WriteStartElement("cols", Main);
        for (var i = 0; i < sheet.Columns.Count; i++)
            x.WriteRaw(string.Create(CultureInfo.InvariantCulture, $"""<col min="{i + 1}" max="{i + 1}" width="{sheet.Columns[i].Width}" customWidth="1"/>"""));
        x.WriteEndElement();

        x.WriteStartElement("sheetData", Main);
        var row = 1;
        x.WriteStartElement("row", Main);
        for (var i = 0; i < sheet.Columns.Count; i++) Cell(x, i, row, sheet.Columns[i].Name, Header);
        x.WriteEndElement();
        foreach (var values in sheet.Rows)
        {
            row++;
            x.WriteStartElement("row", Main);
            for (var i = 0; i < values.Count; i++) Cell(x, i, row, values[i], 0);
            x.WriteEndElement();
        }
        x.WriteEndElement();
        x.WriteRaw($"""<autoFilter ref="A1:{Letter(sheet.Columns.Count - 1)}{row}"/>""");
        x.WriteEndElement();
    }

    private static void Cell(XmlWriter x, int column, int row, object? value, int style)
    {
        if (value is null or "") return;
        x.WriteStartElement("c", Main);
        x.WriteAttributeString("r", $"{Letter(column)}{row}");
        if (value is string text)
        {
            // Excel keeps such a cell as text even after someone edits it.
            if (style == 0 && text.TrimStart() is ['=' or '+' or '-' or '@', ..]) style = QuotedText;
            Style(x, style);
            x.WriteAttributeString("t", "inlineStr");
            x.WriteStartElement("is", Main);
            x.WriteStartElement("t", Main);
            x.WriteAttributeString("xml", "space", null, "preserve");
            x.WriteString(Clean(text));
            x.WriteEndElement();
            x.WriteEndElement();
        }
        else
        {
            Style(x, value is DateTime ? Date : value is decimal ? Money : style);
            x.WriteElementString("v", Main, value is DateTime at
                ? at.ToOADate().ToString(CultureInfo.InvariantCulture)
                : Convert.ToString(value, CultureInfo.InvariantCulture));
        }
        x.WriteEndElement();
    }

    private static void Style(XmlWriter x, int style)
    {
        if (style > 0) x.WriteAttributeString("s", style.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>0 is A, 25 is Z, 26 is AA.</summary>
    private static string Letter(int column) => column < 26 ? ((char)('A' + column)).ToString() : Letter(column / 26 - 1) + Letter(column % 26);

    /// <summary>Takes out what XML does not allow (half of an emoji, control letters) and keeps every other letter as it was typed.</summary>
    private static string Clean(string text)
    {
        var kept = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length && kept.Length < MaxCellText - 1; i++)
        {
            if (i + 1 < text.Length && char.IsSurrogatePair(text[i], text[i + 1])) kept.Append(text[i]).Append(text[++i]);
            else if (XmlConvert.IsXmlChar(text[i])) kept.Append(text[i]);
        }
        return CodedLetter().Replace(kept.ToString(), "_x005F_$1");
    }

    // Excel reads "_x0041_" inside text as the letter A, so the words "_x0041_" need a mark of their own.
    [GeneratedRegex("_(x[0-9A-Fa-f]{4}_)")]
    private static partial Regex CodedLetter();

    private static XmlWriter Open(ZipArchive zip, string path) =>
        XmlWriter.Create(zip.CreateEntry(path, CompressionLevel.Fastest).Open(), new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = true });

    private static void Part(ZipArchive zip, string path, string xml)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
        writer.Write("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
        writer.Write(xml.Trim());
    }
}
