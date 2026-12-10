using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Services.Ai;

/// <summary>
/// The AI version of the report analyzer. It asks the AI service first and keeps only answers that make sense
/// (a real category, a real priority). When the service is off or answers badly, the keyword analyzer decides.
/// </summary>
public sealed class AiReportAnalyzer(IAiClient ai, KeywordReportAnalyzer fallback) : IReportAnalyzer
{
    public async Task<ReportAnalysis> AnalyzeAsync(string title, string description, IReadOnlyCollection<string> flags, IReadOnlyList<Category> categories)
    {
        var plain = await fallback.AnalyzeAsync(title, description, flags, categories);

        var request = new AiReportRequest(title, description, flags, categories.Select(c => new AiCategory(c.Id, c.Name, c.Keywords ?? "")).ToList());
        var reply = await ai.AnalyzeReportAsync(request);
        if (reply is null) return plain;

        var categoryId = categories.Any(c => c.Id == reply.CategoryId) ? reply.CategoryId : plain.CategoryId;
        var priority = reply.Priority is not null && Statuses.ReportPriority.All.Contains(reply.Priority) ? reply.Priority : plain.Priority;
        var summary = string.IsNullOrWhiteSpace(reply.Summary) ? plain.Summary : reply.Summary.Trim()[..Math.Min(reply.Summary.Trim().Length, 200)];
        return new ReportAnalysis(categoryId, priority, summary);
    }
}
