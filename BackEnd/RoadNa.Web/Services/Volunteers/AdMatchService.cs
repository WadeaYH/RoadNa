using System.Globalization;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>
/// One suggestion. A person (<see cref="UserId"/>) is invited to the ad; an offer that is here already (<see cref="OfferId"/>) is used for it.
/// <see cref="Why"/> is written from what is saved, never by the AI. <see cref="Busy"/>: enough questions wait for them already, so they cannot be invited now.
/// <see cref="CheckTraining"/>: the work needs a trained person, and nobody has checked what this one says about it.
/// </summary>
public sealed record AdMatch(int? UserId, int? OfferId, string Name, string Owner, bool Thing, string? PhotoUrl, bool FitsWell, string Why, bool Busy, bool CheckTraining = false);

/// <summary>
/// The best matches of one open ad. <see cref="Total"/> counts all of them, <see cref="Best"/> are the first few. <see cref="Wait"/>: is the AI still looking?
/// <see cref="Invites"/> is false once the ad has started: then only offers are shown.
/// </summary>
public sealed record AdMatches(int AdId, string Title, string Day, DateOnly Date, List<AdMatch> Best, int Total, AdFitWait Wait = AdFitWait.None, bool Invites = true);

/// <summary>Suggestions for the manager: who and what fits an open ad. People decide: nothing is invited or accepted by itself.</summary>
public interface IAdMatchService
{
    /// <summary>The city's open ads with free places, the soonest first.</summary>
    Task<List<AdMatches>> ListForCityAsync(int municipalityId);
    /// <summary>Asks the AI about the skills and things it has not judged yet for the city's open ads. False when it does not answer. Runs in the background (<see cref="AdFitWorker"/>).</summary>
    Task<bool> JudgeAsync(int municipalityId, CancellationToken cancel);
    /// <summary>The things this person can offer for this ad with one press: checked, not in use, not needed back before it starts, and they fit.</summary>
    Task<List<VolunteerOffer>> ListThingsForAsync(VolunteerAd ad, int userId);
}

public sealed class AdMatchService(
    IVolunteerRepository ads, IVolunteerProfileRepository profiles, IVolunteerFitRepository fits,
    IAdFitSignal signal, IAiClient ai, IUnitOfWork unitOfWork, TimeProvider clock) : IAdMatchService
{
    /// <summary>For one ad and one round, so a city with very many volunteers does not keep the model busy for long.</summary>
    private const int MaxWords = 200;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<List<AdMatches>> ListForCityAsync(int municipalityId)
    {
        var open = await OpenAsync(municipalityId);
        if (open.Count == 0) return [];
        var (now, today) = (Now, AmmanTime.Today(Now));
        var ids = open.Select(a => a.Id).ToList();
        var people = await PeopleAsync(municipalityId);
        var offers = await fits.ListNewOffersAsync(municipalityId);
        var answers = (await fits.ListForAdsAsync(ids)).ToDictionary(f => (f.AdId, f.Kind, f.Words), f => f.Answer);
        var applied = await fits.ListAppliedAsync(ids);

        var best = open.Select(ad => (Ad: ad, Rows: Rank(ad, people, offers, answers, applied[ad.Id].ToHashSet(), now))).ToList();
        var shownPeople = best.SelectMany(b => b.Rows.Where(r => AdMatching.Shows(r.Facts, ForThings(b.Ad))).Take(AdMatching.Shown)).Select(r => r.Person?.UserId).OfType<int>().Distinct().ToList();
        var helped = shownPeople.Count == 0 ? [] : await fits.CountHelpedAsync(municipalityId, today.Year, shownPeople);
        var busy = shownPeople.Count == 0 ? [] : (await ads.CountOpenQuestionsAsync(shownPeople, now)).Where(q => q.Value >= InviteRules.MostOpenQuestions).Select(q => q.Key).ToHashSet();

        return best.Select(b => new AdMatches(b.Ad.Id, b.Ad.Title, AmmanTime.ToLocal(b.Ad.StartsAt).ToString("ddd d MMM", CultureInfo.InvariantCulture), InviteRules.FirstDay(b.Ad, now),
            b.Rows.Where(r => AdMatching.Shows(r.Facts, ForThings(b.Ad))).Take(AdMatching.Shown).Select(r => Write(r, today, helped, busy)).ToList(), b.Rows.Count(r => AdMatching.Shows(r.Facts, ForThings(b.Ad))),
            signal.Look(b.Ad.Id, b.Rows.Any(r => r.Facts.Answer is null)), InviteRules.Invites(b.Ad, now))).ToList();
    }

    public async Task<List<VolunteerOffer>> ListThingsForAsync(VolunteerAd ad, int userId)
    {
        var mine = (await fits.ListNewOffersAsync(ad.MunicipalityId, userId)).Where(o => o.Thing is not null && !InviteRules.BackTooEarly(o.Thing.BackBy, ad, Now)).ToList();
        if (mine.Count == 0) return [];
        var answers = (await fits.ListForAdsAsync([ad.Id])).ToDictionary(f => (f.Kind, f.Words), f => f.Answer);
        return mine.Where(o => answers.TryGetValue(FitWords.Of(o), out var said) ? said == Statuses.VolunteerFit.Helps : FitWords.Share($"{ad.Title} {ad.Details}", FitWords.Of(o).Words)).ToList();
    }

    private static bool ForThings(VolunteerAd ad) => ad.Kind == Statuses.VolunteerAdKind.Resources;

    public async Task<bool> JudgeAsync(int municipalityId, CancellationToken cancel)
    {
        await fits.ForgetOldAsync(Now);
        var open = await OpenAsync(municipalityId);
        if (open.Count == 0) return true;
        var wanted = (await PeopleAsync(municipalityId)).Select(p => (Kind: Statuses.VolunteerFitKind.Person, Words: FitWords.OfPerson(p.Profile?.Skills, p.Name)))
            .Concat((await fits.ListNewOffersAsync(municipalityId)).Select(FitWords.Of)).Distinct().ToList();
        var known = (await fits.ListForAdsAsync(open.Select(a => a.Id).ToList())).Select(f => (f.AdId, f.Kind, f.Words)).ToHashSet();
        foreach (var ad in open)
        {
            foreach (var part in wanted.Where(w => !known.Contains((ad.Id, w.Kind, w.Words))).Take(MaxWords).Chunk(FitWords.PerQuestion))
            {
                var items = part.Select((w, i) => new AiFitItem($"a{i + 1}", w.Kind, w.Words)).ToList();
                var details = FitWords.Clean(ad.Details);
                var asked = new AiFitRequest(ad.Kind, FitWords.Clean(ad.Title) is { Length: > 0 } title ? title : ad.Code, details.Length == 0 ? null : details, items);
                var reply = await ai.JudgeFitAsync(asked, cancel);
                if (FitWords.Read(reply, asked) is not { } said) return false;
                var model = reply!.Model ?? "";
                foreach (var item in items) fits.Add(new VolunteerFit { AdId = ad.Id, Kind = item.Type, Words = item.Words, Answer = said[item.Key], Model = model[..Math.Min(60, model.Length)], JudgedAt = Now });
                await unitOfWork.SaveChangesAsync();
                signal.Answered();
            }
        }
        return true;
    }

    private async Task<List<VolunteerAd>> OpenAsync(int municipalityId)
    {
        var open = (await ads.ListOpenAsync(Now)).Where(a => a.MunicipalityId == municipalityId).ToList();
        if (open.Count == 0) return [];
        var filled = await ads.ListFilledAsync(open.Select(a => a.Id).ToList());
        return open.Where(a => filled.GetValueOrDefault(a.Id) < a.Spots).ToList();
    }

    /// <summary>Everybody the manager can invite now, the same people as <see cref="VolunteerInviteService.InviteAsync"/> allows.</summary>
    private async Task<List<VolunteerRow>> PeopleAsync(int municipalityId) => (await profiles.ListForCityAsync(municipalityId)).Where(p => p.Available).ToList();

    private sealed record Row(MatchFacts Facts, FreeTime? Time, bool FitsWell, VolunteerRow? Person, VolunteerOffer? Offer, bool Away);

    private static List<Row> Rank(VolunteerAd ad, List<VolunteerRow> people, List<VolunteerOffer> offers, Dictionary<(int, string, string), string> answers, HashSet<int> applied, DateTime now)
    {
        var forThings = ForThings(ad);
        var text = $"{ad.Title} {ad.Details}";
        var invites = InviteRules.Invites(ad, now);
        Row Make(string kind, string words, bool rightKind, IEnumerable<FreeTime> times, VolunteerRow? person, VolunteerOffer? offer, bool away)
        {
            var (when, time) = AdMatching.Compare(times, ad.StartsAt, ad.EndsAt, now);
            var facts = new MatchFacts(kind == Statuses.VolunteerFitKind.Thing, rightKind, when, answers.GetValueOrDefault((ad.Id, kind, words)), FitWords.Share(text, words));
            return new Row(facts, time, AdMatching.FitsWell(facts, forThings), person, offer, away);
        }

        // Nobody new is invited after the start. A thing goes only to the city its owner lives in, so for things nobody of another city is suggested.
        var rows = people.Where(p => invites && !applied.Contains(p.UserId) && (!forThings || p.HomeCityId == ad.MunicipalityId)).Select(p => Make(Statuses.VolunteerFitKind.Person, FitWords.OfPerson(p.Profile?.Skills, p.Name),
                p.Profile is null || (forThings ? p.Profile.CanLend : p.Profile.CanWork), p.Profile?.FreeTimes ?? [], p, null, p.HomeCityId != ad.MunicipalityId))
            // A lent thing that must be back before the ad starts is of no use for it.
            .Concat(offers.Where(o => !InviteRules.BackTooEarly(o.Thing?.BackBy, ad, now)).Select(o =>
            {
                var (kind, words) = FitWords.Of(o);
                return Make(kind, words, kind == Statuses.VolunteerFitKind.Thing || !forThings, o.FreeTimes, null, o, false);
            }));
        // Also those that are not shown: whoever the AI has not judged yet can still come into the list.
        return rows.OrderByDescending(r => r.FitsWell).ThenByDescending(r => r.Facts.Helps).ThenBy(r => r.Facts.When).ThenBy(r => r.Away).ThenBy(r => r.Offer?.Id ?? 0).ThenBy(r => r.Person?.UserId ?? 0).ToList();
    }

    private static AdMatch Write(Row r, DateOnly today, Dictionary<int, int> helped, HashSet<int> busy)
    {
        var check = r.Facts.Answer == Statuses.VolunteerFit.Check;
        // An offer from before the calendar says in its own words when.
        var when = r.Offer is { FreeTimes.Count: 0, Availability.Length: > 0 } old ? Sentence(old.Availability) : AdMatching.When(r.Facts.When, r.Time, today);
        if (r.Person is { } p)
        {
            var skill = r.Facts.Helps && p.Profile?.Skills is { Length: > 0 } said ? Sentence(said) : null;
            return new AdMatch(p.UserId, null, p.Name, p.Name, false, null, r.FitsWell, Join(skill, when, AdMatching.Helped(helped.GetValueOrDefault(p.UserId))), busy.Contains(p.UserId), check);
        }
        var o = r.Offer!;
        var name = o.Thing is { } thing && thing.Type != Statuses.ThingType.Space ? $"{o.What}, {ThingUnits.Words(thing.Quantity, thing.Unit)}" : Short(o.What);
        var arrives = o.Thing is not { } t ? null : t.WithDriver == true ? "It comes with a driver." : t.Delivery switch
        {
            Statuses.ThingDelivery.Bring => "The resident brings it.",
            Statuses.ThingDelivery.Collect => "The city collects it.",
            _ => null,
        };
        return new AdMatch(null, o.Id, name, o.User.FullName, o.Kind == Statuses.VolunteerOfferKind.Resources, o.Thing?.Photos.FirstOrDefault()?.PhotoUrl, r.FitsWell, Join($"From {o.User.FullName}.", when, arrives), false, check);
    }

    private static string Join(params string?[] parts) => string.Join(' ', parts.Where(p => p is not null));
    private static string Sentence(string text) => Short(text) is var s && ".!?…".Contains(s[^1]) ? s : s + ".";
    private static string Short(string text)
    {
        const int most = 90;
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length <= most) return text;
        var cut = text.LastIndexOf(' ', most);
        return text[..(cut > most / 2 ? cut : most)].TrimEnd(',', ' ', '.') + "…";
    }
}
