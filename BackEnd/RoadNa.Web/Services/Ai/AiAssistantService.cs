using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Ai;

/// <summary>Text for a chat bubble.</summary>
public sealed record AiAnswer(string Text, bool FromAi);

/// <summary>
/// The AI chat for staff (RAG). The analysis cards are in Services/Briefings.
/// The person's role and city are read from their account here, so the browser can never ask for another city's data.
/// Residents have no AI helper.
/// </summary>
public interface IAiAssistantService
{
    Task<Result<AiAnswer>> AskAsync(int staffId, string question);
}

public sealed class AiAssistantService(
    IAiClient ai, IRepository<AppUser> users, ICurrentUser current) : IAiAssistantService
{
    private const int MaxQuestionLength = 500;

    public async Task<Result<AiAnswer>> AskAsync(int staffId, string question)
    {
        var staff = await FindStaffAsync(staffId);
        if (staff is null) return NotForYou();
        question = (question ?? "").Trim();
        if (question.Length == 0) return Result<AiAnswer>.Fail("Write your question first.");
        if (question.Length > MaxQuestionLength) return Result<AiAnswer>.Fail($"Keep the question under {MaxQuestionLength} characters.");

        var reply = await ai.ChatAsync(new AiChatRequest(staff.MunicipalityId ?? current.MunicipalityId ?? 0, staff.Role, question));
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
}
