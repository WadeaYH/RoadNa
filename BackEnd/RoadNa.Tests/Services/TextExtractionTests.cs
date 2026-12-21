using System.IO.Compression;
using System.Text;
using RoadNa.Web.Services.AiDocuments;
using RoadNa.Web.Services.AiDocuments.Extraction;

namespace RoadNa.Tests.Services;

/// <summary>Taking the text out of uploaded files, and refusing, with the file's name and a reason, what cannot become text.</summary>
public class TextExtractionTests
{
    private static readonly DocumentTextReader Reader = new(
        [new PlainTextExtractor(), new HtmlTextExtractor(), new PdfTextExtractor(), new DocxTextExtractor(), new XlsxTextExtractor(), new PptxTextExtractor()]);

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static byte[] Zip(params (string Path, string Xml)[] parts)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
            foreach (var (path, xml) in parts)
            {
                using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
                writer.Write(xml);
            }
        return memory.ToArray();
    }

    /// <summary>A real, tiny, one-page PDF written by hand (the table at the end tells where each object starts).</summary>
    private static byte[] Pdf(string? text)
    {
        var content = text is null ? "" : $"BT /F1 12 Tf 72 700 Td ({text}) Tj ET";
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        };
        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) pdf.Append($"{o:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return Encoding.Latin1.GetBytes(pdf.ToString());
    }

    private static string Text(string file, byte[] bytes)
    {
        var read = Reader.Read(file, bytes);
        Assert.True(read.Succeeded, read.Error);
        return read.Value;
    }

    private static string Refusal(string file, byte[] bytes)
    {
        var read = Reader.Read(file, bytes);
        Assert.False(read.Succeeded, "this file should have been refused");
        return read.Error;
    }

    // ---- files that become text ----

    [Theory]
    [InlineData("rules.txt")]
    [InlineData("rules.md")]
    [InlineData("table.csv")]
    [InlineData("data.json")]
    [InlineData("notes.log")]
    [InlineData("settings.conf")]      // an unknown ending is fine when the bytes are plain text
    [InlineData("README")]             // no ending at all
    public void Text_like_files_are_read_as_they_are(string file) =>
        Assert.Equal("Critical reports need a crew within 4 hours.", Text(file, Utf8("Critical reports need a crew within 4 hours.")));

    [Fact]
    public void Arabic_text_and_a_byte_order_mark_are_kept()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Utf8("يجب أن يصل الفريق خلال ٤ ساعات")).ToArray();
        Assert.Equal("يجب أن يصل الفريق خلال ٤ ساعات", Text("rules.txt", bytes));
    }

    [Fact]
    public void Utf16_text_is_read()
    {
        var bytes = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes("Budget rules for Irbid")).ToArray();
        Assert.Equal("Budget rules for Irbid", Text("budget.txt", bytes));
    }

    [Fact]
    public void Html_keeps_the_words_and_drops_scripts_styles_and_tags()
    {
        var html = "<html><head><style>p{color:red}</style><script>alert('x')</script></head><body><h1>Vests</h1><p>Wear the &amp; green vest.</p><!-- hidden --></body></html>";
        var text = Text("page.html", Utf8(html));
        Assert.Contains("Vests", text);
        Assert.Contains("Wear the & green vest.", text);
        Assert.DoesNotContain("alert", text);
        Assert.DoesNotContain("color:red", text);
        Assert.DoesNotContain("<", text);
    }

    [Fact]
    public void A_pdf_with_text_is_read()
    {
        Assert.Contains("Night crews wear green vests", Text("policy.pdf", Pdf("Night crews wear green vests")));
    }

    [Fact]
    public void A_docx_gives_its_paragraphs_and_table_cells()
    {
        var word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var xml = $"<w:document xmlns:w=\"{word}\"><w:body><w:p><w:r><w:t>First paragraph</w:t></w:r></w:p>" +
                  "<w:p><w:r><w:t xml:space=\"preserve\">Second </w:t></w:r><w:r><w:t>paragraph</w:t></w:r></w:p>" +
                  "<w:tbl><w:tr><w:tc><w:p><w:r><w:t>Cell A</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>Cell B</w:t></w:r></w:p></w:tc></w:tr></w:tbl></w:body></w:document>";
        var text = Text("policy.docx", Zip(("word/document.xml", xml)));
        Assert.Contains("First paragraph\nSecond paragraph", text);
        Assert.Contains("Cell A", text);
        Assert.Contains("Cell B", text);
    }

    [Fact]
    public void A_pptx_gives_each_slide_in_order()
    {
        string Slide(string words) => $"<p:sld xmlns:p=\"p\" xmlns:a=\"a\"><p:cSld><p:spTree><p:sp><p:txBody><a:p><a:r><a:t>{words}</a:t></a:r></a:p></p:txBody></p:sp></p:spTree></p:cSld></p:sld>";
        var file = Zip(("ppt/presentation.xml", "<p:presentation xmlns:p=\"p\"/>"), ("ppt/slides/slide10.xml", Slide("Tenth")), ("ppt/slides/slide2.xml", Slide("Second")), ("ppt/slides/slide1.xml", Slide("First")));
        var text = Text("deck.pptx", file);
        Assert.True(text.IndexOf("First") < text.IndexOf("Second") && text.IndexOf("Second") < text.IndexOf("Tenth"), text);
    }

    [Fact]
    public void An_xlsx_gives_every_row_with_shared_and_inline_text_and_numbers()
    {
        var shared = "<sst xmlns=\"x\"><si><t>Department</t></si><si><t>Budget</t></si><si><r><t>Ro</t></r><r><t>ads</t></r></si></sst>";
        var sheet = "<worksheet xmlns=\"x\"><sheetData>" +
                    "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c></row>" +
                    "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>2</v></c><c r=\"B2\"><v>12500</v></c></row>" +
                    "<row r=\"3\"><c r=\"A3\" t=\"inlineStr\"><is><t>Lighting</t></is></c><c r=\"B3\"><v>8000</v></c></row></sheetData></worksheet>";
        var text = Text("budget.xlsx", Zip(("xl/workbook.xml", "<workbook xmlns=\"x\"/>"), ("xl/sharedStrings.xml", shared), ("xl/worksheets/sheet1.xml", sheet)));
        Assert.Contains("Department | Budget", text);
        Assert.Contains("Roads | 12500", text);
        Assert.Contains("Lighting | 8000", text);
    }

    [Fact]
    public void Extra_blank_lines_and_odd_characters_are_cleaned_up()
    {
        Assert.Equal("One\n\nTwo", Text("a.txt", Utf8("One  \r\n\r\n\r\n\r\n\u0007Two\r\n")));
    }

    // ---- files that are refused, each with a message that names the file and says why ----

    [Fact]
    public void A_picture_is_refused_even_when_it_is_named_like_a_text_file()
    {
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13 };
        foreach (var name in new[] { "scan.png", "notes.txt", "photo" })
        {
            var message = Refusal(name, png);
            Assert.Contains($"\"{name}\"", message);
            Assert.Contains("image", message);
        }
        Assert.Contains("image", Refusal("p.jpg", [0xFF, 0xD8, 0xFF, 0xE0, 0, 16]));
    }

    [Fact]
    public void A_program_and_an_archive_are_refused()
    {
        Assert.Contains("executable", Refusal("setup.exe", [0x4D, 0x5A, 0x90, 0, 3, 0, 0, 0]));
        Assert.Contains("executable", Refusal("tool.bin", [0x7F, 0x45, 0x4C, 0x46, 2, 1, 1, 0]));
        Assert.Contains("archive", Refusal("files.zip", Zip(("a.txt", "hello world"))));
        Assert.Contains("archive", Refusal("files.gz", [0x1F, 0x8B, 8, 0, 0, 0]));
        Assert.Contains("archive", Refusal("renamed.docx.txt", Zip(("a.txt", "hello world"))));
    }

    [Fact]
    public void A_text_file_that_starts_with_two_letters_of_a_signature_is_still_text()
    {
        Assert.Equal("MZ cities are listed below", Text("cities.txt", Utf8("MZ cities are listed below")));
        Assert.Equal("BMI limits for crews", Text("limits.txt", Utf8("BMI limits for crews")));
    }

    [Fact]
    public void Old_office_files_say_which_new_format_to_save_as()
    {
        var old = new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0 };
        Assert.Contains(".docx", Refusal("old.doc", old));
        Assert.Contains(".xlsx", Refusal("old.xls", old));
        Assert.Contains(".pptx", Refusal("old.ppt", old));
        Assert.Contains("\"memo.rtf\"", Refusal("memo.rtf", Utf8("{\\rtf1 hello}")));
    }

    [Fact]
    public void A_scanned_pdf_with_no_text_layer_is_refused_with_the_reason()
    {
        var message = Refusal("scan.pdf", Pdf(null));
        Assert.Contains("\"scan.pdf\"", message);
        Assert.Contains("scan", message);
    }

    [Fact]
    public void Wrong_names_and_damaged_files_are_refused()
    {
        Assert.Contains("PDF", Refusal("report.txt", Pdf("hello there")));
        Assert.Contains("not a real PDF", Refusal("fake.pdf", Utf8("this is only text")));
        Assert.Contains("not a real .docx", Refusal("fake.docx", Utf8("this is only text")));
        Assert.Contains("not a Word", Refusal("empty.docx", Zip(("other.xml", "<a/>"))));
        Assert.Contains("is empty", Refusal("empty.txt", []));
        Assert.Contains("no readable text", Refusal("blank.txt", Utf8("  \n \n")));
        Assert.Contains("binary", Refusal("data.dat", [1, 2, 0, 3, 4, 5]));
        Assert.Contains("UTF-8", Refusal("latin.txt", [0x63, 0x61, 0x66, 0xE9, 0xE9, 0xFF, 0xFE, 0x61]));
    }

    [Fact]
    public void A_zip_bomb_inside_an_office_file_is_refused_not_unpacked()
    {
        var huge = "<w:document xmlns:w=\"w\"><w:body>" + new string('a', 1000) + "</w:body></w:document>";
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            using var entry = zip.CreateEntry("word/document.xml", CompressionLevel.SmallestSize).Open();
            var chunk = Utf8(huge);
            for (var i = 0; i < 120_000; i++) entry.Write(chunk);   // about 120 MB once unpacked, a few hundred KB zipped
        }
        var message = Refusal("bomb.docx", memory.ToArray());
        Assert.Contains("\"bomb.docx\"", message);
    }

    [Fact]
    public void Too_much_text_is_refused_with_the_limit()
    {
        var message = Refusal("book.txt", Utf8(new string('a', DocumentTextReader.MaxCharacters + 10)));
        Assert.Contains("Split it", message);
    }
}
