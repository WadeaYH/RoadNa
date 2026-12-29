using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>One person who was accepted to help with a report. <see cref="Given"/> is null until the manager records the help. <see cref="When"/> is said for somebody the city asked: they said yes to that day and those hours.</summary>
public sealed record ReportHelperCard(string Name, string? OtherCity, string Kind, string What, string? Given, string? When = null);

/// <summary>Who helps with a report. One report can have many people: some take part in the repair, others lend something.</summary>
public interface IReportHelpService
{
    /// <summary>Everyone a manager accepted for the report, or null when the report does not exist or belongs to another city.</summary>
    Task<List<ReportHelperCard>?> ListAsync(int reportId);
    /// <summary>How many different people gave help that was recorded. This number is all residents see.</summary>
    Task<int> CountHelpedAsync(int reportId);
}

public sealed class ReportHelpService(IVolunteerRepository volunteers, IRepository<Report> reports, TimeProvider clock) : IReportHelpService
{
    public async Task<List<ReportHelperCard>?> ListAsync(int reportId)
    {
        if (await reports.FirstOrDefaultAsync(r => r.Id == reportId) is not { } report) return null; // the report carries the city filter
        var rows = await volunteers.ListReportHelpersAsync(reportId);
        var times = await volunteers.ListOfferTimesAsync(rows.Select(h => h.AskId).OfType<int>().ToList());
        var today = AmmanTime.Today(clock.GetUtcNow().UtcDateTime);
        return rows
            .Select(h => new ReportHelperCard(h.Name, h.HomeCityId == report.MunicipalityId ? null : h.HomeCity, h.Kind, h.What, HelpGiven.Text(h.Hours, h.Items),
                h.AskId is int ask && times[ask].FirstOrDefault() is { } time ? FreeTimes.Words(time, today) : null))
            .ToList();
    }

    public async Task<int> CountHelpedAsync(int reportId) =>
        (await volunteers.ListReportHelpersAsync(reportId)).Where(h => h.Hours is not null || h.Items is not null).Select(h => h.UserId).Distinct().Count();
}

/// <summary>What a volunteer gave: hours of work, things, or both. The same rule for people who applied to an ad and people who offered.</summary>
public static class HelpGiven
{
    public static string? Problem(decimal? hours, string? items, decimal maxHours) =>
        hours is null && string.IsNullOrWhiteSpace(items) ? "Write the hours or the items they gave."
        : hours is <= 0 || hours > maxHours ? $"Hours must be more than 0 and at most {maxHours:0}."
        : items?.Trim().Length > 300 ? "The list of items is too long (up to 300 characters)."
        : null;

    public static string? Clean(string? items) => string.IsNullOrWhiteSpace(items) ? null : items.Trim();

    /// <summary>"3.5 hours", "2 wheelbarrows", "3.5 hours, 2 wheelbarrows", or null when nothing is recorded.</summary>
    public static string? Text(decimal? hours, string? items)
    {
        var time = hours is decimal h ? $"{h.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} {(h == 1 ? "hour" : "hours")}" : null;
        return time is null ? items : items is null ? time : $"{time}, {items}";
    }
}
