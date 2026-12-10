using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Work;

/// <summary>Advice after a rejected check (step 13): how risky the leftover problem is, which priority fits, and a note for the crew.</summary>
public sealed record Reassessment(string Risk, string Priority, string Work, string Note);

/// <summary>
/// Gives the supervisor a suggestion to edit before sending a job back. Today plain rules decide;
/// a class that asks the AI service can replace this one with a single line in ServiceModule (Strategy).
/// </summary>
public interface IReassessmentAdvisor
{
    Task<Result<Reassessment>> AdviseAsync(int orderId, string reason);
}

public sealed class RuleReassessmentAdvisor(IWorkOrderRepository workOrders, IReportRepository reports) : IReassessmentAdvisor
{
    private static readonly string[] SeriousWords = ["danger", "unsafe", "deep", "collapse", "hole", "children", "traffic"];

    public async Task<Result<Reassessment>> AdviseAsync(int orderId, string reason)
    {
        reason = (reason ?? "").Trim();
        if (reason.Length < 5) return Result<Reassessment>.Fail("Say what is still wrong first.");
        var order = await workOrders.FindAsync(orderId);
        var report = order is null ? null : await reports.FindAsync(order.ReportId);
        if (order is null || report is null) return Result<Reassessment>.Fail("Job not found.");

        // A serious leftover problem keeps (or raises) the priority; otherwise it stays as it was. Work already done never lowers it.
        var serious = SeriousWords.Any(word => reason.Contains(word, StringComparison.OrdinalIgnoreCase));
        var risk = serious ? "High" : report.Priority == Statuses.ReportPriority.Low ? "Low" : "Medium";
        var priority = serious && Array.IndexOf(Statuses.ReportPriority.All, report.Priority) < Array.IndexOf(Statuses.ReportPriority.All, Statuses.ReportPriority.High)
            ? Statuses.ReportPriority.High : report.Priority;
        return Result<Reassessment>.Ok(new Reassessment(
            risk, priority,
            "Finish the repair described in the supervisor's reason, then take a new after photo from the same spot as the before photo.",
            $"Rework needed: {reason} Remaining risk is {risk.ToLowerInvariant()}, so the suggested priority is {priority}."));
    }
}
