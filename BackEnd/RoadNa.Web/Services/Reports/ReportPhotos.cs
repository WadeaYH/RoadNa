using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Services.Reports;

/// <summary>The rules between a resident who changes the photos of a report and the reviewer who decides about it.</summary>
public static class ReportPhotos
{
    public const string Decided = "A reviewer has looked at your report, so its photos stay.";
    public const string Changed = "The photos changed, look again.";

    public static string Lock(int reportId) => $"report-photos-{reportId}";

    /// <summary>Says which photos a page showed. It is different as soon as one photo comes or goes.</summary>
    public static string Seen(IEnumerable<int> photoIds) => string.Join('-', photoIds.Order());

    /// <summary>A photo the resident added after sending the report.</summary>
    public static bool AddedLater(ReportPhoto photo, Report report) => photo.CreatedAt > report.CreatedAt;
}
