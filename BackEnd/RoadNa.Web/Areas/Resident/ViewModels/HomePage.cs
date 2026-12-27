using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>The resident's home: the report being worked on, their other reports, their newest messages, what was fixed in the city this week, an open vote and a volunteer ad.</summary>
public sealed record HomePage(ProfileView Me, ReportRow? Lead, string? LeadPhoto, IReadOnlyList<ReportRow> Others, IReadOnlyList<ArchiveRow> Archive,
    ProposalCard? FirstVote, AdCard? FirstAd, int OpenAds, IReadOnlyList<NoteRow> News, int Unread, DateTime Now)
{
    public string Greeting => AmmanTime.Greeting(Now);

    public IReadOnlyList<ArchiveRow> FixedThisWeek { get; } =
        Archive.Where(r => r.Stage == Statuses.ReportStage.Closed && r.ClosedAt >= Now.AddDays(-7)).Take(3).ToList();

    /// <summary>One line under a report: the status in words, and for a fixed one the day and the resident's own stars.</summary>
    public string Line(ReportRow r)
    {
        if (r.Status != ReportStatus.Fixed || Archive.FirstOrDefault(a => a.ReportId == r.Id) is not { ClosedAt: { } closed } row) return r.Line;
        var day = $"Fixed on {AmmanTime.Day(closed)}";
        return row.Stars is { } stars ? $"{day}. You gave it {stars} of 5" : day;
    }

    /// <summary>The report to show big: the newest one in progress, or else the newest one still waiting. Closed reports are never big.</summary>
    public static ReportRow? PickLead(IReadOnlyList<ReportRow> mine) =>
        mine.FirstOrDefault(r => r.Status == ReportStatus.InProgress) ?? mine.FirstOrDefault(r => r.Status == ReportStatus.Received);
}
