using System.IO.Compression;
using System.Xml;

namespace RoadNa.Web.Services.AiDocuments.Extraction;

/// <summary>
/// Word, Excel and PowerPoint files (.docx, .xlsx, .pptx) are zip files full of XML. This reads one part of them safely:
/// an entry may not unpack to more than <see cref="MaxPartBytes"/> (a "zip bomb" is refused), and XML never loads outside files or DTDs.
/// </summary>
internal sealed class OpenXmlZip : IDisposable
{
    private const long MaxPartBytes = 100L * 1024 * 1024;
    private readonly ZipArchive zip;

    private OpenXmlZip(ZipArchive zip) => this.zip = zip;

    public static OpenXmlZip? TryOpen(byte[] content)
    {
        try { return new OpenXmlZip(new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read)); }
        catch (InvalidDataException) { return null; }
    }

    public bool Has(string path) => zip.GetEntry(path) is not null;

    public IEnumerable<string> Names(string folder, string suffix = ".xml") =>
        zip.Entries.Select(e => e.FullName).Where(n => n.StartsWith(folder, StringComparison.Ordinal) && n.EndsWith(suffix, StringComparison.Ordinal));

    /// <summary>An XML reader over one part, or null when the part is missing. Throws InvalidDataException when it is too big.</summary>
    public XmlReader? Open(string path)
    {
        var entry = zip.GetEntry(path);
        if (entry is null) return null;
        if (entry.Length > MaxPartBytes) throw new InvalidDataException("A part of the file is too big once unpacked.");

        var bytes = new MemoryStream();
        using (var stream = entry.Open())
        {
            var buffer = new byte[81920];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                bytes.Write(buffer, 0, read);
                if (bytes.Length > MaxPartBytes) throw new InvalidDataException("A part of the file is too big once unpacked.");
            }
        }
        bytes.Position = 0;
        return XmlReader.Create(bytes, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true });
    }

    public void Dispose() => zip.Dispose();
}
