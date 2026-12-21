using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.AiDocuments.Extraction;

/// <summary>
/// Turns the bytes of one kind of file into plain text. One class per kind (Strategy): to read a new kind of file,
/// write a class and register it in <see cref="AiDocumentModule"/>; nothing else changes.
/// </summary>
public interface ITextExtractor
{
    /// <summary>True for the file extensions this extractor reads, written with the dot and in lower case (".pdf").</summary>
    bool Handles(string extension);

    /// <summary>The text of the file, or a short reason (without the file name; the reader adds it) when it cannot be read.</summary>
    Result<string> Extract(byte[] content);
}
