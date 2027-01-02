using System.Text.Json;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Briefings.Sections;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Briefings;

/// <summary>
/// One step on a card. <see cref="Benefit"/> is the model's line (empty without it); <see cref="Fact"/> is the saved record behind the step.
/// <see cref="Done"/> says how it ended, or is null while it is still to do.
/// </summary>
public sealed record BriefingStep(string Title, string Benefit, string Fact, string When, string? Done, string? PageName, string? Href);

/// <summary>One figure of the card. <see cref="Was"/> is its value in the earlier analysis; <see cref="Up"/> is null when it did not change.</summary>
public sealed record BriefingNumber(BriefingMetric Metric, string? Was = null, bool? Up = null)
{
    /// <summary>"good", "bad", or empty when neither way is good news.</summary>
    public string Tone => Up is null || Metric.Better.Length == 0 ? "" : Up == (Metric.Better == BriefingMetric.Higher) ? "good" : "bad";
}

public enum BriefingState { Preparing, NoData, Ready }

/// <summary>One AI card: a page's part of the city's daily analysis, with its steps checked again when the page opened.</summary>
public sealed record BriefingCard(BriefingSection Section, BriefingState State, string Level, BriefingPart? Part, List<BriefingStep> Steps,
    bool ByModel, DateTime? WrittenAt, DateTime? NextAt)
{
    public List<BriefingNumber> Numbers { get; init; } = [];
    /// <summary>When the figures are compared with an earlier analysis: its time. Null = there is nothing to compare with.</summary>
    public DateTime? ComparedWith { get; init; }
    /// <summary>The "Refresh" button. Null for people who may not press it, and while there is nothing to refresh.</summary>
    public BriefingAgain? Again { get; init; }
    public bool AllDone => Steps.Count > 0 && Steps.All(s => s.Done is not null);

    public IEnumerable<BriefingStep> Today => Steps.Where(s => s.When == "today");
    public IEnumerable<BriefingStep> Later => Steps.Where(s => s.When != "today");
}

/// <summary>What "Refresh" can do now. <see cref="Failed"/>: the last press got no answer, so it did not count.</summary>
public sealed record BriefingAgain(int Left, bool Writing, bool Failed)
{
    public string State => Writing ? "writing" : Failed ? "failed" : "ready";
    public string Text => Writing ? "RoadNa AI is writing a new one. You can go on working."
        : Failed ? "RoadNa AI did not answer, so the old text stays. This one did not count."
        : Left == 0 ? $"Refreshed {BriefingService.RefreshesADay} times today." : $"{Left} left today";
}

public interface IBriefingService
{
    /// <summary>The card of one page for the signed-in person, or null when they may not read it (or have no city).</summary>
    Task<BriefingCard?> GetCardAsync(string section);
    /// <summary>True when 6:00 am has passed since the city's analysis (or it was written without the model ten minutes ago, or does not exist yet).</summary>
    Task<bool> IsDueAsync(int municipalityId);
    /// <summary>Reads the city's figures, lets the local model write the analysis, and saves it.</summary>
    /// <param name="onlyByModel">For "Refresh": without an answer from the model nothing is saved, and it says false.</param>
    Task<bool> WriteAsync(int municipalityId, CancellationToken cancel = default, bool onlyByModel = false);
    /// <summary>"Refresh" for the city of the signed-in manager or super admin: a new analysis in the background, for every card of the city.</summary>
    Task<Result> RefreshAsync();
    /// <summary>How the refresh goes, or null for people who may not press it.</summary>
    Task<BriefingAgain?> GetAgainAsync();
}

public sealed class BriefingService(
    IAiBriefingRepository briefings, IRepository<Municipality> cities, IEnumerable<IBriefingSource> sources,
    IAiClient ai, IBriefingRefresh refresh, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock) : IBriefingService
{
    /// <summary>The hour in Jordan when the analysis is written, before the shift.</summary>
    public const int MorningHour = 6;
    /// <summary>How soon to try again when the model could not write it.</summary>
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(10);
    /// <summary>How often one city can press "Refresh" from one 6:00 am to the next (the owner's choice). The model also has other work.</summary>
    public const int RefreshesADay = 2;
    private const int NumbersShown = 3;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The next 6:00 am in Jordan, as UTC.</summary>
    public static DateTime NextMorning(DateTime now) => AmmanTime.LastAt(MorningHour, now).AddDays(1);

    public async Task<BriefingCard?> GetCardAsync(string key)
    {
        if (user.MunicipalityId is not int cityId || !BriefingSections.CanRead(user.Role, key)) return null;
        var section = BriefingSections.Get(key);
        var row = await briefings.LatestAsync(cityId);
        if (row is null) return new(section, BriefingState.Preparing, BriefingLevel.Info, null, [], false, null, null);

        var now = clock.GetUtcNow().UtcDateTime;
        var content = Read(row);
        var part = content.Parts.FirstOrDefault(p => p.Figures.Key == key);
        var next = row.ByModel ? NextMorning(now) : row.GeneratedAt + RetryAfter;
        if (part is null || part.Figures.Facts.Count == 0) return new(section, BriefingState.NoData, BriefingLevel.Info, null, [], row.ByModel, row.GeneratedAt, next);

        // The dashboard collects the steps of every subject this person may read; the other pages show only their own.
        var actions = BriefingProgress.Plan(content.Actions)
            .Where(a => key == BriefingSections.Operations ? BriefingSections.CanRead(user.Role, a.Section) : a.Section == key).ToList();
        // The same rules look at the city again, only for the subjects of these steps. The model is not asked.
        var current = new List<BriefingFigures>();
        foreach (var source in sources.Where(s => actions.Any(a => a.Section == s.Key))) current.Add(await source.ReadAsync(cityId, now));
        var steps = actions.Select(a => Step(a, key, content, current)).ToList();
        var facts = current.SelectMany(f => f.Facts).ToList();

        var level = BriefingProgress.Level(steps, part.Figures.Facts, facts);
        if (BriefingProgress.Story(steps, part.Analysis, facts, row.GeneratedAt, next, now) is { } story) part = part with { Headline = story.Headline, Analysis = story.Text };
        // The dashboard and the heat map show these bars in a card of their own. (Analyses from before that change still hold the bars.)
        if (key is BriefingSections.Operations or BriefingSections.Places) part = part with { Figures = part.Figures with { Bars = [] } };

        var (numbers, comparedWith) = await NumbersAsync(cityId, key, part.Figures.Metrics, row.GeneratedAt);
        return new(section, BriefingState.Ready, level, part, steps, row.ByModel, row.GeneratedAt, next) { Numbers = numbers, ComparedWith = comparedWith, Again = await GetAgainAsync() };
    }

    /// <summary>The figures next to those of the last analysis the model wrote on an earlier day. Two amounts that read the same on the card count as the same.</summary>
    private async Task<(List<BriefingNumber>, DateTime?)> NumbersAsync(int cityId, string key, List<BriefingMetric> metrics, DateTime writtenAt)
    {
        var shown = metrics.Take(NumbersShown).ToList();
        var earlier = await briefings.LatestByModelBeforeAsync(cityId, AmmanTime.DayStart(writtenAt));
        var before = earlier is null ? null : Read(earlier).Parts.FirstOrDefault(p => p.Figures.Key == key)?.Figures.Metrics;
        // Money and the hours of volunteers start again at 0 on 1 January, so they are not compared with a day of last year.
        if (earlier is not null && AmmanTime.Today(earlier.GeneratedAt).Year != AmmanTime.Today(writtenAt).Year)
            before = key == BriefingSections.Money ? null : before?.Where(b => b.Label != VolunteersSource.HoursThisYear).ToList();
        var numbers = shown.Select(m => before?.FirstOrDefault(b => b.Label == m.Label) is { Amount: { } was } old && m.Amount is { } now
            ? new BriefingNumber(m, old.Value, now == was || m.Value == old.Value ? null : now > was) : new BriefingNumber(m)).ToList();
        return (numbers, numbers.Any(n => n.Was is not null) ? earlier!.GeneratedAt : null);
    }

    // The person who runs the city. A supervisor reads the card and does not press.
    private int? CityToRefresh => user.Role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin ? user.MunicipalityId : null;

    public async Task<BriefingAgain?> GetAgainAsync()
    {
        if (CityToRefresh is not int cityId) return null;
        // The first one since 6:00 am is the daily analysis itself; every other one was a refresh. One without the model never counts.
        var written = await briefings.CountByModelSinceAsync(cityId, AmmanTime.LastAt(MorningHour, clock.GetUtcNow().UtcDateTime));
        return new(Math.Max(0, RefreshesADay - Math.Max(0, written - 1)), refresh.IsWriting(cityId), refresh.Failed(cityId));
    }

    public async Task<Result> RefreshAsync()
    {
        if (await GetAgainAsync() is not { } again) return Result.Fail("Only the manager of the city can refresh this.");
        var cityId = CityToRefresh!.Value;
        if (await briefings.LatestAsync(cityId) is null) return Result.Fail("The first analysis is being written.");
        if (again.Writing) return Result.Fail(Already);
        if (again.Left == 0) return Result.Fail($"It was refreshed {RefreshesADay} times today. The next analysis comes at 6:00 am.");
        return refresh.Ask(cityId) ? Result.Ok() : Result.Fail(Already);
    }

    private const string Already = "RoadNa AI is writing a new one already.";

    private static BriefingContent Read(AiBriefing row) => JsonSerializer.Deserialize<BriefingContent>(row.Content, Json)!;

    public async Task<bool> IsDueAsync(int municipalityId)
    {
        var row = await briefings.LatestAsync(municipalityId);
        var now = clock.GetUtcNow().UtcDateTime;
        return row is null || row.GeneratedAt < AmmanTime.LastAt(MorningHour, now) || (!row.ByModel && now - row.GeneratedAt >= RetryAfter);
    }

    public async Task<bool> WriteAsync(int municipalityId, CancellationToken cancel = default, bool onlyByModel = false)
    {
        var city = await cities.FindAsync(municipalityId);
        if (city is null) return false;
        var now = clock.GetUtcNow().UtcDateTime;

        var figures = new List<BriefingFigures>();
        foreach (var source in sources) figures.Add(await source.ReadAsync(municipalityId, now));
        var known = figures.Where(f => f.Facts.Count > 0).ToList();

        // One call for the whole city: all cards get their text from the same reading of the same facts.
        var reply = known.Count == 0 ? null : await ai.WriteBriefingAsync(new AiBriefingRequest(city.Name, Say.Date(now),
            known.Select(f => new AiBriefingSection(f.Key, f.Facts.Select(x => new AiBriefingFact(x.Id, x.Level, x.Text, x.Next)).ToList())).ToList()), cancel);
        if (onlyByModel && reply?.ByModel != true) return false;
        var content = Compose(figures, reply);

        // A version written without the model is replaced, not kept beside the better one.
        var row = await briefings.LatestAsync(municipalityId);
        if (row is null || row.ByModel) briefings.Add(row = new AiBriefing { MunicipalityId = municipalityId });
        row.Content = JsonSerializer.Serialize(content, Json);
        row.ByModel = reply?.ByModel == true;
        row.Model = row.ByModel ? reply!.Model : null;
        row.GeneratedAt = now;
        await unitOfWork.SaveChangesAsync();
        return true;
    }

    /// <summary>Joins the figures with the model's text. Without the model the facts speak for themselves.</summary>
    internal static BriefingContent Compose(List<BriefingFigures> figures, AiBriefingReply? reply)
    {
        var parts = figures.Select(f => reply?.Sections.GetValueOrDefault(f.Key) is { } text ? new BriefingPart(f, text.Headline, text.Analysis) : Plain(f)).ToList();
        var facts = figures.SelectMany(f => f.Facts.Where(x => x.Next is not null).Select(x => (Section: f.Key, Fact: x))).ToList();
        // The model orders the steps and says why; the step itself always comes from the facts.
        var actions = (reply?.Actions ?? [])
            .Select(a => (a.Why, Source: facts.FirstOrDefault(f => a.Facts.Contains(f.Fact.Id)))).Where(x => x.Source.Fact is not null)
            .Select(x => new BriefingAction(x.Source.Section, x.Source.Fact.Id, x.Source.Fact.Next!, x.Why, BriefingLevel.When(x.Source.Fact.Level))).ToList();
        // A step the model left out still shows on its own page, explained by its fact.
        actions.AddRange(facts.Where(f => BriefingLevel.Rank(f.Fact.Level) < 2 && actions.All(a => a.FactId != f.Fact.Id)).OrderBy(f => BriefingLevel.Rank(f.Fact.Level))
            .Select(f => new BriefingAction(f.Section, f.Fact.Id, f.Fact.Next!, "", BriefingLevel.When(f.Fact.Level))).ToList());
        return new(parts, actions);
    }

    private static BriefingPart Plain(BriefingFigures f)
    {
        var top = f.Facts.OrderBy(x => BriefingLevel.Rank(x.Level)).Take(2).ToList();
        var headline = top.Count == 0 ? "" : top[0].Level switch
        {
            BriefingLevel.Urgent => "Something here needs action", BriefingLevel.Watch => "Keep an eye on this",
            BriefingLevel.Good => "This is going well", _ => "Where things stand",
        };
        return new(f, headline, string.Join(" ", top.Select(x => x.Text)));
    }

    private BriefingStep Step(BriefingAction action, string shownOn, BriefingContent content, List<BriefingFigures> current)
    {
        var fact = content.Parts.SelectMany(p => p.Figures.Facts).First(f => f.Id == action.FactId);
        var home = BriefingSections.Get(action.Section);
        var elsewhere = action.Section != shownOn;
        var done = StepKey.DoneText(fact, current.FirstOrDefault(f => f.Key == action.Section)?.Steps);
        // The person who decides is asked to decide. Everyone else reads that the decision is still missing.
        if (CityManagers.DecidesEscalations(user.Role) && StepKey.DecisionOn(fact) is { } reference)
            return new($"Decide on {reference}", action.Why, fact.Text, action.When, done, "Your decisions", "/admin/dashboard#escalated");
        return new(action.Title, action.Why, fact.Text, action.When, done, elsewhere ? home.PageName : null, elsewhere ? home.Href : null);
    }
}
