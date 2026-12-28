using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Export;

namespace RoadNa.Web.Services.Figures;

/// <summary>The archive as an Excel file: one row for each closed report, in Jordan time. It holds no name, phone or email of a resident.</summary>
public static class ArchiveWorkbook
{
    /// <summary>One file takes this many reports, the newest first. With more, the page and the file both say so.</summary>
    public const int MaxRows = 10_000;

    private static readonly ExcelColumn[] Columns =
    [
        new("Number", 16), new("Report", 46), new("Kind", 20), new("Area", 22), new("How it ended", 18), new("Priority", 11), new("Department", 24), new("Crew", 20),
        new("Reported (Jordan time)", 24), new("Closed (Jordan time)", 24), new("Hours open", 12), new("Rating out of 5", 15),
    ];

    public static byte[] Build(Paged<ArchiveRow> found, ArchiveFilter filter, DateTime nowUtc) => ExcelFile.Write(
        new ExcelSheet("Archive", Columns, found.Items.Select(r => (IReadOnlyList<object?>)
        [
            r.Reference, r.Title, r.Category, r.Area, OutcomeText.Of(r.Outcome), Capital(r.Priority), r.Department, r.Team,
            Local(r.CreatedAt), r.ClosedAt is DateTime closed ? Local(closed) : null,
            r.ClosedAt is DateTime end ? Math.Round((end - r.CreatedAt).TotalHours, 1) : null, r.Stars,
        ])),
        new ExcelSheet("About this file", [new("What", 24), new("Value", 60)], About(found, filter, nowUtc)));

    private static IEnumerable<IReadOnlyList<object?>> About(Paged<ArchiveRow> found, ArchiveFilter filter, DateTime nowUtc)
    {
        yield return ["Made on (Jordan time)", Local(nowUtc)];
        yield return ["Reports in this file", found.Items.Count];
        if (found.Total > found.Items.Count)
            yield return ["Not in this file", string.Create(CultureInfo.InvariantCulture, $"{found.Total - found.Items.Count:N0} older reports. One file takes the newest {MaxRows:N0}.")];
        if (filter.Words is { } words) yield return ["Search", words];
        if (filter.Outcome is { } outcome) yield return ["How it ended", OutcomeText.Of(outcome)];
        if (filter.Department is { } department) yield return ["Department", department];
        if (filter.SentIn is { } month) yield return ["Sent in", month.ToString("MMMM yyyy", CultureInfo.InvariantCulture)];
        if (filter.Since is { } since) yield return ["Closed after", Local(since)];
    }

    // Whole seconds: Excel shows no more.
    private static DateTime Local(DateTime utc)
    {
        var at = AmmanTime.ToLocal(utc);
        return at.AddTicks(-(at.Ticks % TimeSpan.TicksPerSecond));
    }

    private static string Capital(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];
}
