using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>One closed report in the archive table, with the words and chip for its outcome.</summary>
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
    public int OpenDays => Row.ClosedAt is null ? 0 : Math.Max(0, (int)Math.Round((Row.ClosedAt.Value - Row.CreatedAt).TotalDays));
    /// <summary>"closed same day", "open 1 day", "open 4 days".</summary>
    public string OpenText => OpenDays == 0 ? "closed same day" : $"open {OpenDays} day{(OpenDays == 1 ? "" : "s")}";
    public DateTime Finished => Row.ClosedAt ?? Row.CreatedAt;
    public string FinishedText => Finished.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
}

public sealed record ArchivePage(IReadOnlyList<ArchiveLine> Lines, DateTime Now, bool ViewOnly)
{
    public IEnumerable<string> Departments => Lines.Select(l => l.Row.Department).Where(d => d != null).Select(d => d!).Distinct().Order();
}
