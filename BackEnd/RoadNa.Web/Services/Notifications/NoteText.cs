namespace RoadNa.Web.Services.Notifications;

/// <summary>Makes a text fit its column. A longer one stops after a whole word and, when there is a page with all of it, says which.</summary>
public static class NoteText
{
    /// <summary>What a message and a history line can hold.</summary>
    public const int Max = 300;

    /// <param name="restAt">Where the whole text stands, for example "on the job page". Only a page that really shows it.</param>
    public static string Fit(string text, string? restAt = null, int max = Max)
    {
        if (text.Length <= max) return text;
        var more = restAt is null ? "..." : $"... Read all of it {restAt}.";
        var room = max - more.Length;
        var end = text.LastIndexOfAny([' ', '\n', '\r', '\t'], room);      // a word that ends exactly at the edge still fits
        if (end < room / 2) end = char.IsHighSurrogate(text[room - 1]) ? room - 1 : room;   // one endless word: cut it, but never through a sign
        return text[..end].TrimEnd(' ', '\n', '\r', '\t', ',', ';', ':', '.') + more;
    }
}
