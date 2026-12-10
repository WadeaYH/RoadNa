using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Services.Ai;

/// <summary>Text for a card or a chat bubble. <see cref="FromAi"/> is false when the plain built-in text was used instead.</summary>
public sealed record AiAnswer(string Text, bool FromAi);

/// <summary>
/// The AI helpers for staff: dashboard summary cards, finance analysis and the RAG chat.
/// The person's role and city are read from their account here, so the browser can never ask for another city's data.
/// Residents have no AI helper.
/// </summary>
public interface IAiAssistantService
{
    Task<Result<AiAnswer>> SummarizeDashboardAsync(int staffId);
    Task<Result<AiAnswer>> AnalyzeFinanceAsync(int staffId, int year);
    Task<Result<AiAnswer>> AskAsync(int staffId, string question);
}

public sealed class AiAssistantService(
    IAiClient ai, IRepository<AppUser> users, IDashboardService dashboard, IFinanceService finance) : IAiAssistantService
{
    private const int MaxQuestionLength = 500;

    public async Task<Result<AiAnswer>> SummarizeDashboardAsync(int staffId)
    {
        var staff = await FindStaffAsync(staffId);
        if (staff is null) return NotForYou();

        var figures = await dashboard.GetFiguresAsync();
        var reply = await ai.SummarizeAsync(new AiFiguresRequest(staff.MunicipalityId ?? 0, "dashboard", figures));
        return Result<AiAnswer>.Ok(reply is null ? new AiAnswer(PlainDashboardText(figures), false) : new AiAnswer(reply.Text, true));
    }

    public async Task<Result<AiAnswer>> AnalyzeFinanceAsync(int staffId, int year)
    {
        var staff = await FindStaffAsync(staffId);
        if (staff is null || staff.Role is not (Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin)) return NotForYou();

        var money = await finance.ListMoneyAsync(year);
        var reply = await ai.SummarizeAsync(new AiFiguresRequest(staff.MunicipalityId ?? 0, "finance", new { year, departments = money }));
        return Result<AiAnswer>.Ok(reply is null ? new AiAnswer(PlainFinanceText(money, year), false) : new AiAnswer(reply.Text, true));
    }

    public async Task<Result<AiAnswer>> AskAsync(int staffId, string question)
    {
        var staff = await FindStaffAsync(staffId);
        if (staff is null) return NotForYou();
        question = (question ?? "").Trim();
        if (question.Length < 3) return Result<AiAnswer>.Fail("Write your question first.");
        if (question.Length > MaxQuestionLength) return Result<AiAnswer>.Fail($"Keep the question under {MaxQuestionLength} characters.");

        var reply = await ai.ChatAsync(new AiChatRequest(staff.MunicipalityId ?? 0, staff.Role, question));
        return reply is null
            ? Result<AiAnswer>.Fail("The assistant is not available right now. Please try again later.")
            : Result<AiAnswer>.Ok(new AiAnswer(reply.Text, true));
    }

    // Staff = anyone who is not a resident. Returns null for residents and unknown accounts.
    private async Task<AppUser?> FindStaffAsync(int staffId)
    {
        var user = await users.FindAsync(staffId);
        return user is null || user.Role == Statuses.AppUserRole.Resident ? null : user;
    }

    private static Result<AiAnswer> NotForYou() => Result<AiAnswer>.Fail("The AI helper is for staff only.");

    private static string PlainDashboardText(CityFigures f)
    {
        var lines = new List<string>
        {
            $"{f.ToReview} reports wait for review and {f.Waiting} wait for a free crew.",
            $"{f.InProgress} jobs are in progress and {f.ToCheck} wait for the supervisor.",
            f.OverdueJobs == 0 ? "No job is overdue." : $"{f.OverdueJobs} jobs are overdue.",
            $"{f.TeamsFree} crews are free and {f.TeamsBusy} are busy."
        };
        if (f.OnTimePercent is not null) lines.Add($"{f.OnTimePercent}% of the jobs checked in the last 30 days were on time.");
        return string.Join(" ", lines);
    }

    private static string PlainFinanceText(List<DepartmentMoney> money, int year)
    {
        if (money.Count == 0) return $"No budget is set for {year} yet.";
        var tight = money.Where(m => m.Budget > 0 && m.Spent / m.Budget >= 0.8m).Select(m => m.Name).ToList();
        var total = money.Sum(m => m.Budget);
        var spent = money.Sum(m => m.Spent);
        var text = $"{spent:N0} of {total:N0} JOD is spent in {year}.";
        return tight.Count == 0 ? text + " No department has used 80% of its budget." : text + $" Close to the limit: {string.Join(", ", tight)}.";
    }
}
