using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>One line in a list of the resident's own reports. What it says about the state comes from <see cref="ReportStatus"/>.</summary>
public sealed record ReportRow(int Id, string Title, string Reference, string CategoryName, string? Place, string Stage, DateTime CreatedAt)
{
    /// <summary><paramref name="homeCityId"/> is the resident's own city: a report in another one says which.</summary>
    public static ReportRow From(Report r, int? homeCityId)
    {
        var other = homeCityId is int home && home != r.MunicipalityId ? CityName.Greater(r.Municipality.Name) : null;
        return new(r.Id, r.Title, r.Reference, r.Category?.Name ?? "", other ?? r.Area?.Name, r.Stage, r.CreatedAt) { OtherCity = other };
    }

    /// <summary>The city that has the report, when it is not the resident's own.</summary>
    public string? OtherCity { get; init; }

    /// <summary>All reports of one resident, newest first, with the reason of the rejected ones.</summary>
    public static async Task<IReadOnlyList<ReportRow>> ListAsync(IReportService reports, int residentId, int? homeCityId) =>
        await DecorateAsync(reports, await reports.ListMineAsync(residentId), homeCityId);

    /// <summary>The rows of these reports, with the reason of the rejected ones and which fixed ones were rated.</summary>
    public static async Task<IReadOnlyList<ReportRow>> DecorateAsync(IReportService reports, IReadOnlyList<Report> found, int? homeCityId)
    {
        var mine = found.Select(r => From(r, homeCityId)).ToList();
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

/// <summary>One page of the resident's reports. <see cref="Counts"/> says how many fit the search in each tab.</summary>
public sealed record MyReportsPage(Paged<ReportRow> Reports, IReadOnlyDictionary<string, int> Counts, string Show, bool Searched)
{
    public int Count(string group) => group == "all" ? Counts.Values.Sum() : Counts.Where(c => ReportStatus.Of(c.Key).Group == group).Sum(c => c.Value);
}
