using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.ForYou;

public sealed record ForYouTile(string Key, string Title, string Value, string Text, string? Sentence, string Href, string Action, string Why, bool Pinned);

/// <param name="Learned">False: these are the usual three of the role, because there is too little to learn from.</param>
/// <param name="Hidden">How many cards the person said not to show.</param>
public sealed record ForYouPage(bool On, bool Learned, string Role, IReadOnlyList<ForYouTile> Tiles, int Hidden);

/// <summary>
/// "For you" on the dashboard: the three things this person needs most, chosen once a week by the rules in <see cref="ForYouCards"/>.
/// Always for the signed-in person and the city they work in, so nobody can ask for somebody else's.
/// </summary>
public interface IForYouService
{
    /// <summary>Null for a role without the dashboard, or when no city is chosen.</summary>
    Task<ForYouPage?> GetAsync();
    /// <summary>"Always show" or "do not show" one card; null gives it back to RoadNa.</summary>
    Task<Result> ChooseAsync(string? card, string? choice);
    Task<Result> ShowAllAgainAsync();
    /// <summary>"Keep things ready for me". Off: counting stops at once.</summary>
    Task<Result> TurnAsync(bool on);
    /// <summary>Deletes every count and card of this person in this city.</summary>
    Task<Result> ForgetAsync();
    /// <summary>The subjects this person asks and opens most, for the first questions in the AI chat. Empty when it is off, and for a role without the dashboard.</summary>
    Task<IReadOnlyList<string>> ListSubjectsAsync();
    /// <summary>For the background worker: this week's cards of everybody in this city who has none yet, and old counts deleted.</summary>
    Task ChooseWeekAsync(int cityId, CancellationToken stop = default);
}

public sealed class ForYouService(
    IUserActivityRepository activity, IRepository<ForYouCard> cards, IRepository<UserSetting> settings, IActivityCounter counter, IForYouNumbers numbers,
    IAiClient ai, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock) : IForYouService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateOnly Week => ForYouCards.WeekOf(Now);
    private DateTime WeekStart => AmmanTime.ToUtc(Week.ToDateTime(TimeOnly.MinValue));

    private (int Me, string Role, int City)? Who =>
        user is { UserId: { } me, Role: { } role, MunicipalityId: { } city } && ForYouCards.HasDashboard(role) ? (me, role, city) : null;

    public async Task<ForYouPage?> GetAsync()
    {
        if (Who is not var (me, role, city)) return null;
        if (!await counter.IsOnAsync(me)) return new ForYouPage(false, false, role, [], 0);

        var (order, learned) = ForYouCards.Rank(role, await activity.ListAsync(a => a.UserId == me && a.MunicipalityId == city), Week);
        var mine = (await cards.ListAsync(c => c.UserId == me && c.MunicipalityId == city)).ToDictionary(c => c.Card);
        // This week's cards stay the same all week; before the worker chose them the same rules choose here.
        var place = mine.Values.Where(c => learned && c.Place is not null && c.ChosenAt >= WeekStart).ToDictionary(c => c.Card);
        string? ChoiceOf(ForYouPick p) => mine.GetValueOrDefault(p.Card.Key)?.Choice;

        var tiles = new List<ForYouTile>();
        foreach (var p in order.Where(p => ChoiceOf(p) != Statuses.ForYouCardChoice.Never)
                     .OrderBy(p => ChoiceOf(p) == Statuses.ForYouCardChoice.Always ? 0 : 1).ThenBy(p => place.GetValueOrDefault(p.Card.Key)?.Place ?? byte.MaxValue).Take(ForYouCards.Shown))
        {
            var saved = place.GetValueOrDefault(p.Card.Key);
            var pinned = ChoiceOf(p) == Statuses.ForYouCardChoice.Always;
            var (value, text) = await numbers.ReadAsync(p.Card.Key, city);
            tiles.Add(new ForYouTile(p.Card.Key, p.Card.Title, value, text, saved?.Sentence, p.Card.Href, p.Card.Action, pinned ? "You pinned this." : saved?.Reason ?? p.Why, pinned));
        }
        return new ForYouPage(true, learned, role, tiles, order.Count(p => ChoiceOf(p) == Statuses.ForYouCardChoice.Never));
    }

    public async Task<Result> ChooseAsync(string? card, string? choice)
    {
        if (Who is not var (me, role, city)) return Result.Fail(NotForYou);
        if (choice is not (null or Statuses.ForYouCardChoice.Always or Statuses.ForYouCardChoice.Never)
            || !ForYouCards.All.Any(c => c.Key == card && ForYouCards.MayOpen(c, role))) return Result.Fail("There is no such card.");
        return await LockedAsync(me, async () =>
        {
            var row = await cards.FirstOrDefaultAsync(c => c.UserId == me && c.MunicipalityId == city && c.Card == card);
            if (row is null) cards.Add(row = new ForYouCard { UserId = me, MunicipalityId = city, Card = card! });
            row.Choice = choice;
        });
    }

    public async Task<Result> ShowAllAgainAsync()
    {
        if (Who is not var (me, _, city)) return Result.Fail(NotForYou);
        return await LockedAsync(me, async () =>
        {
            foreach (var row in await cards.ListAsync(c => c.UserId == me && c.MunicipalityId == city && c.Choice == Statuses.ForYouCardChoice.Never)) row.Choice = null;
        });
    }

    public async Task<Result> TurnAsync(bool on)
    {
        if (Who is not var (me, _, _)) return Result.Fail(NotForYou);
        return await LockedAsync(me, async () =>
        {
            var row = await settings.FirstOrDefaultAsync(s => s.UserId == me);
            if (row is null) settings.Add(row = new UserSetting { UserId = me });
            row.ForYou = on;
        });
    }

    public async Task<Result> ForgetAsync()
    {
        if (Who is not var (me, _, city)) return Result.Fail(NotForYou);
        return await LockedAsync(me, () => activity.ForgetAsync(me, city));
    }

    public async Task<IReadOnlyList<string>> ListSubjectsAsync()
    {
        if (Who is not var (me, role, city) || !await counter.IsOnAsync(me)) return [];
        var since = Week.AddDays(-7 * ForYouCards.WeeksCounted);
        var mine = await activity.ListAsync(a => a.UserId == me && a.MunicipalityId == city && a.Role == role && a.WeekStart > since);
        return mine.Select(a => (Card: a.Kind == Statuses.UserActivityKind.Subject ? a.Name : ForYouCards.All.FirstOrDefault(c => c.Pages.Contains(a.Name))?.Key, a.Times))
            .Where(a => a.Card is not null).GroupBy(a => a.Card!).OrderByDescending(g => g.Sum(a => a.Times)).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).ToList();
    }

    public async Task ChooseWeekAsync(int cityId, CancellationToken stop = default)
    {
        await activity.PurgeAsync(Week.AddDays(-7 * ForYouCards.WeeksKept));
        foreach (var person in (await activity.ListAsync(a => a.MunicipalityId == cityId)).GroupBy(a => a.UserId))
        {
            var role = person.MaxBy(a => a.WeekStart)!.Role;
            if (!ForYouCards.HasDashboard(role) || !await counter.IsOnAsync(person.Key)) continue;
            var saved = await cards.ListAsync(c => c.UserId == person.Key && c.MunicipalityId == cityId);
            if (saved.Any(c => c.Place is not null && c.ChosenAt >= WeekStart)) continue;
            var (order, learned) = ForYouCards.Rank(role, person, Week);
            if (!learned) continue;

            var hidden = saved.Where(c => c.Choice == Statuses.ForYouCardChoice.Never).Select(c => c.Card).ToHashSet();
            var three = order.Where(p => !hidden.Contains(p.Card.Key)).Take(ForYouCards.Shown).ToList();
            var sentences = await WriteAsync(role, three, stop);
            foreach (var row in saved) (row.Place, row.Reason, row.Sentence) = (null, null, null);
            for (var i = 0; i < three.Count; i++)
            {
                var row = saved.Find(c => c.Card == three[i].Card.Key);
                if (row is null) cards.Add(row = new ForYouCard { UserId = person.Key, MunicipalityId = cityId, Card = three[i].Card.Key });
                (row.Place, row.Reason, row.Sentence, row.ChosenAt) = ((byte)(i + 1), three[i].Why, sentences.GetValueOrDefault(three[i].Card.Key), Now);
            }
            await unitOfWork.SaveChangesAsync();
        }
    }

    /// <summary>One short sentence for each card, when the model is on. It gets no numbers, and a sentence with a number in it is not used.</summary>
    private async Task<Dictionary<string, string>> WriteAsync(string role, List<ForYouPick> three, CancellationToken stop)
    {
        var reply = await ai.WriteForYouAsync(new AiForYouRequest(role, three.Select(p => new AiForYouCard(p.Card.Key, p.Card.Title, p.Card.About)).ToList()), stop);
        return (reply?.Sentences ?? []).Where(s => three.Any(p => p.Card.Key == s.Key) && IsShortAndPlain(s.Value)).ToDictionary(s => s.Key, s => s.Value.Trim());
    }

    public static bool IsShortAndPlain(string? text) => text?.Trim() is { Length: > 0 and <= 120 } t && !t.Any(char.IsDigit) && !t.Contains('%');

    private async Task<Result> LockedAsync(int me, Func<Task> work)
    {
        try
        {
            await unitOfWork.LockedAsync($"for-you:{me}", async () => { await work(); return await unitOfWork.SaveChangesAsync(); });
            return Result.Ok();
        }
        catch (BusyException) { return Result.Fail("Please try again in a moment."); }
    }

    private const string NotForYou = "This is for staff with a dashboard.";
}
