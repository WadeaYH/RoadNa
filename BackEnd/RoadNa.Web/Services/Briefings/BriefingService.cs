using System.Text.Json;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Briefings.Sections;

namespace RoadNa.Web.Services.Briefings;

public sealed record BriefingStep(string Title, string Why, string When, string? PageName, string? Href);

public enum BriefingState { Preparing, NoData, Ready }

/// <summary>One AI card: a page's part of the city's daily analysis.</summary>
public sealed record BriefingCard(BriefingSection Section, BriefingState State, string Level, BriefingPart? Part, List<BriefingStep> Steps,
    bool ByModel, DateTime? WrittenAt, DateTime? NextAt)
{
    public IEnumerable<BriefingStep> Today => Steps.Where(s => s.When == "today");
    public IEnumerable<BriefingStep> Later => Steps.Where(s => s.When != "today");
}

public interface IBriefingService
{
    /// <summary>The card of one page for the signed-in person, or null when they may not read it (or have no city).</summary>
    Task<BriefingCard?> GetCardAsync(string section);
    /// <summary>True when the city's analysis is a day old (or was written without the model ten minutes ago, or does not exist yet).</summary>
    Task<bool> IsDueAsync(int municipalityId);
    /// <summary>Reads the city's figures, lets the local model write the analysis, and saves it.</summary>
    Task WriteAsync(int municipalityId, CancellationToken cancel = default);
}

public sealed class BriefingService(
    IAiBriefingRepository briefings, IRepository<Municipality> cities, IEnumerable<IBriefingSource> sources,
    IAiClient ai, ICurrentUser user, IUnitOfWork unitOfWork, TimeProvider clock) : IBriefingService
{
    public static readonly TimeSpan Life = TimeSpan.FromHours(24);
    /// <summary>How soon to try again when the model could not write it.</summary>
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(10);
    private const int StepsOnDashboard = 5;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<BriefingCard?> GetCardAsync(string key)
    {
        if (user.MunicipalityId is not int cityId || !BriefingSections.CanRead(user.Role, key)) return null;
        var section = BriefingSections.Get(key);
        var row = await briefings.LatestAsync(cityId);
        if (row is null) return new(section, BriefingState.Preparing, BriefingLevel.Info, null, [], false, null, null);

        var content = JsonSerializer.Deserialize<BriefingContent>(row.Content, Json)!;
        var part = content.Parts.FirstOrDefault(p => p.Figures.Key == key);
        var next = row.GeneratedAt + (row.ByModel ? Life : RetryAfter);
        if (part is null || part.Figures.Facts.Count == 0) return new(section, BriefingState.NoData, BriefingLevel.Info, null, [], row.ByModel, row.GeneratedAt, next);

        // The dashboard collects the steps of every subject this person may read; the other pages show only their own.
        var steps = content.Actions
            .Where(a => key == BriefingSections.Operations ? BriefingSections.CanRead(user.Role, a.Section) : a.Section == key)
            .OrderBy(a => a.When == "today" ? 0 : 1).Take(StepsOnDashboard)
            .Select(a => Step(a, key, content)).ToList();
        var level = BriefingLevel.Worst(part.Figures.Facts.Select(f => f.Level).Append(steps.Any(s => s.When == "today") ? BriefingLevel.Urgent : BriefingLevel.Info));
        return new(section, BriefingState.Ready, level, part, steps, row.ByModel, row.GeneratedAt, next);
    }

    public async Task<bool> IsDueAsync(int municipalityId)
    {
        var row = await briefings.LatestAsync(municipalityId);
        return row is null || clock.GetUtcNow().UtcDateTime - row.GeneratedAt >= (row.ByModel ? Life : RetryAfter);
    }

    public async Task WriteAsync(int municipalityId, CancellationToken cancel = default)
    {
        var city = await cities.FindAsync(municipalityId);
        if (city is null) return;
        var now = clock.GetUtcNow().UtcDateTime;

        var figures = new List<BriefingFigures>();
        foreach (var source in sources) figures.Add(await source.ReadAsync(municipalityId, now));
        var known = figures.Where(f => f.Facts.Count > 0).ToList();

        // One call for the whole city: all cards get their text from the same reading of the same facts.
        var reply = known.Count == 0 ? null : await ai.WriteBriefingAsync(new AiBriefingRequest(city.Name, Say.Date(now),
            known.Select(f => new AiBriefingSection(f.Key, f.Facts.Select(x => new AiBriefingFact(x.Id, x.Level, x.Text, x.Next)).ToList())).ToList()), cancel);
        var content = Compose(figures, reply);

        // A version written without the model is replaced, not kept beside the better one.
        var row = await briefings.LatestAsync(municipalityId);
        if (row is null || row.ByModel) briefings.Add(row = new AiBriefing { MunicipalityId = municipalityId });
        row.Content = JsonSerializer.Serialize(content, Json);
        row.ByModel = reply?.ByModel == true;
        row.Model = row.ByModel ? reply!.Model : null;
        row.GeneratedAt = now;
        await unitOfWork.SaveChangesAsync();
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
            BriefingLevel.Urgent => "Something here needs action today", BriefingLevel.Watch => "Keep an eye on this",
            BriefingLevel.Good => "This is going well", _ => "Where things stand",
        };
        return new(f, headline, string.Join(" ", top.Select(x => x.Text)));
    }

    private static BriefingStep Step(BriefingAction action, string shownOn, BriefingContent content)
    {
        var fact = content.Parts.SelectMany(p => p.Figures.Facts).First(f => f.Id == action.FactId);
        var home = BriefingSections.Get(action.Section);
        var elsewhere = action.Section != shownOn;
        return new(action.Title, action.Why.Length > 0 ? action.Why : fact.Text, action.When, elsewhere ? home.PageName : null, elsewhere ? home.Href : null);
    }
}
