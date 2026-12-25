using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.ForYou;

/// <summary>
/// Counts which staff page the signed-in person opened and the subject of what they asked the AI, for their own "For you" cards.
/// It never keeps words, counts nothing when they turned it off, and never breaks the page it counts.
/// Only people with the dashboard are counted: the off switch and "Forget what I did" are there, so nobody is counted who cannot stop it.
/// </summary>
public interface IActivityCounter
{
    Task CountPageAsync(string page);
    Task CountQuestionAsync(string question);
    Task<bool> IsOnAsync(int userId);
}

public sealed class ActivityCounter(
    IUserActivityRepository activity, IRepository<UserSetting> settings, ICurrentUser user, IUnitOfWork unitOfWork,
    TimeProvider clock, ILogger<ActivityCounter> logger) : IActivityCounter
{
    public Task CountPageAsync(string page) => ForYouCards.Pages.ContainsKey(page) ? CountAsync(Statuses.UserActivityKind.Page, page) : Task.CompletedTask;

    public Task CountQuestionAsync(string question) =>
        ForYouCards.SubjectOf(question) is { } subject ? CountAsync(Statuses.UserActivityKind.Subject, subject) : Task.CompletedTask;

    /// <summary>On until the person turns it off (an account without a settings row never did).</summary>
    public async Task<bool> IsOnAsync(int userId) => (await settings.FirstOrDefaultAsync(s => s.UserId == userId))?.ForYou ?? true;

    private async Task CountAsync(string kind, string name)
    {
        if (user is not { UserId: { } me, Role: { } role, MunicipalityId: { } city } || !ForYouCards.HasDashboard(role)) return;
        try
        {
            if (!await IsOnAsync(me)) return;
            var row = new UserActivity { UserId = me, MunicipalityId = city, Role = role, WeekStart = ForYouCards.WeekOf(clock.GetUtcNow().UtcDateTime), Kind = kind, Name = name, Times = 1 };
            if (await activity.AddOneAsync(row)) return;
            // The first time this week: two tabs at the same moment must not make the row twice
            await unitOfWork.LockedAsync($"for-you:{me}", async () =>
            {
                if (await activity.AddOneAsync(row)) return 0;
                await activity.StartAgainAsync(me, city, role);
                activity.Add(row);
                return await unitOfWork.SaveChangesAsync();
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not count for the For you cards.");
        }
    }
}
