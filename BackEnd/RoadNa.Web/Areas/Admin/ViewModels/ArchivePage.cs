using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>One closed report in the archive, with the words and chip for its outcome.</summary>
public sealed record ArchiveLine(ArchiveRow Row)
{
    public string Outcome => Row.Stage switch
    {
        Statuses.ReportStage.Closed => "fixed",
        Statuses.ReportStage.Merged => "merged",
        Statuses.ReportStage.Withdrawn => "withdrawn",
        _ => "rejected",
    };
    public string OutcomeLabel => char.ToUpperInvariant(Outcome[0]) + Outcome[1..];
    public string Chip => Outcome == "fixed" ? "chip--resolved" : "chip--rejected";
    /// <summary>How long the report was open: "3 h 10 min", "1 day 4 h". Empty when the closing time is not known.</summary>
    public string OpenFor => Row.ClosedAt is DateTime closed ? DurationText.Of(closed - Row.CreatedAt) : "";
    /// <summary>The photo of the card: the finished work, or else the damage.</summary>
    public string? Photo => Row.AfterUrl ?? Row.BeforeUrl;
    /// <summary>Who closed the case: the crew that fixed it, or how it ended without one.</summary>
    public string Closer => Outcome == "fixed" ? Row.Team ?? "Fixed" : OutcomeLabel;
    public string Rating => Outcome != "fixed" ? "Not rated" : Row.Stars is int stars ? $"{stars} of 5" : "No rating yet";
    public string RatingTone => Outcome != "fixed" || Row.Stars is null ? "none" : Row.Stars < 3 ? "low" : "good";
    public DateTime Finished => Row.ClosedAt ?? Row.CreatedAt;
    public string FinishedText => AmmanTime.ToLocal(Finished).ToString("d MMM yyyy", CultureInfo.InvariantCulture);
}

public sealed record ArchivePage(IReadOnlyList<ArchiveLine> Lines, DateTime Now, bool ViewOnly)
{
    public IEnumerable<string> Departments => Lines.Select(l => l.Row.Department).Where(d => d != null).Select(d => d!).Distinct().Order();
}
