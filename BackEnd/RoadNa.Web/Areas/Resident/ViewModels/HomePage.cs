using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Community;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>The resident's home: their latest reports, what was fixed in the city this week, an open vote and their newest messages.</summary>
public sealed record HomePage(ProfileView Me, IReadOnlyList<ReportRow> Latest, IReadOnlyList<ArchiveRow> FixedThisWeek, int OpenVotes, ProposalCard? FirstVote,
    IReadOnlyList<NoteRow> News, DateTime Now)
{
    public string Greeting => AmmanTime.ToLocal(Now).Hour switch { < 12 => "Good morning", < 18 => "Good afternoon", _ => "Good evening" };

    /// <summary>One sentence about the newest report that is still being worked on.</summary>
    public string? Headline => Latest.FirstOrDefault(r => r.Stage is Statuses.ReportStage.InProgress or Statuses.ReportStage.Assigned) is { } r
        ? $"Your report \"{r.Title}\" is {r.StageLabel.ToLowerInvariant()}." : null;

    public static string Update(string stage) => stage switch
    {
        Statuses.ReportStage.Review => "We have your report. A reviewer will look at it soon.",
        Statuses.ReportStage.Waiting => "Your report is accepted and waiting for a crew.",
        Statuses.ReportStage.Assigned => "A crew has taken this on.",
        Statuses.ReportStage.InProgress => "A crew is working on it.",
        Statuses.ReportStage.Checking => "The work is done and is being checked.",
        Statuses.ReportStage.Closed => "Fixed. Thank you for reporting it.",
        _ => "This report is closed.",
    };
}
