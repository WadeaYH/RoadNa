using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>One line in a list of the resident's own reports. What it says about the state comes from <see cref="ReportStatus"/>.</summary>
public sealed record ReportRow(int Id, string Title, string Reference, string CategoryName, string? Place, string Stage, DateTime CreatedAt)
{
    public static ReportRow From(Report r) => new(r.Id, r.Title, r.Reference, r.Category?.Name ?? "", r.Area?.Name, r.Stage, r.CreatedAt);

    /// <summary>All reports of one resident, newest first, with the reason of the rejected ones.</summary>
    public static async Task<IReadOnlyList<ReportRow>> ListAsync(IReportService reports, int residentId)
    {
        var mine = (await reports.ListMineAsync(residentId)).Select(From).ToList();
        var reasons = await reports.RejectReasonsAsync(mine.Where(r => r.Status == ReportStatus.Rejected).Select(r => r.Id).ToList());
        var rated = await reports.RatedAsync(mine.Where(r => r.Status == ReportStatus.Fixed).Select(r => r.Id).ToList());
        return mine.Select(r => r with { Reason = reasons.GetValueOrDefault(r.Id), Rated = rated.Contains(r.Id) }).ToList();
    }

    public ReportStatus Status => ReportStatus.Of(Stage);

    public string Icon => CategoryLook.Icon(CategoryName);

    /// <summary>Why the city said no. Only a rejected report has one.</summary>
    public string? Reason { get; init; }

    public bool Rated { get; init; }

    /// <summary>True for a fixed report that still waits for the resident's stars.</summary>
    public bool CanRate => Status == ReportStatus.Fixed && !Rated;

    /// <summary>One short sentence for a list: the reason of a rejected report, or what is happening.</summary>
    public string Line => Status == ReportStatus.Rejected && !string.IsNullOrWhiteSpace(Reason) ? Reason : Status.Headline;
}

public sealed record ReportSubmittedPage(ReportRow Report, string FirstName);

public sealed record MyReportsPage(IReadOnlyList<ReportRow> Reports, DateTime Now);
