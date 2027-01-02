using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The manager's volunteer screen. Only a city manager can post, answer and publish; everyone else on the screen only looks.</summary>
public sealed record VolunteersPage(ManagerBoard Board, bool CanChange, IReadOnlyList<AdMatches> Matches)
{
    /// <summary>The date in Jordan: the date filter starts here.</summary>
    public DateOnly Today { get; } = AmmanTime.Today(DateTime.UtcNow);

    /// <summary>The shape the page script draws from (camelCase in JSON).</summary>
    public object Data => new
    {
        city = Board.CityName,
        canChange = CanChange,
        today = Today,
        help = new { people = Board.HelpPeople, hours = Board.HelpHours, jobs = Board.HelpJobs, months = Board.HoursByMonth },
        ads = Board.Ads.Select(Ad),
        past = Board.Past.Items.Select(Ad),
        pastTotal = Board.Past.Total,
        offers = Board.Offers.Select(Offer),
        answered = Board.Answered.Items.Select(Offer),
        answeredTotal = Board.Answered.Total,
        reports = Board.OpenReports.Select(r => new { id = r.Id, label = r.Label, area = r.Area }),
        volunteersAll = Board.VolunteersAll,
        ready = Board.VolunteersReady,
        volunteers = Board.Volunteers.Items.Select(v => new { id = v.UserId, name = v.Name, initials = CrewText.Initials(v.Name), area = v.Area, away = v.FromOtherCity, available = v.Available, hasProfile = v.HasProfile,
            work = v.CanWork, lend = v.CanLend, skills = v.Skills, times = v.Times }),
        matches = Matches.Select(m => new
        {
            adId = m.AdId, title = m.Title, day = m.Day, date = m.Date, total = m.Total, invites = m.Invites, wait = m.Wait == AdFitWait.None ? null : m.Wait == AdFitWait.Looking ? "looking" : "silent",
            best = m.Best.Select(b => new { userId = b.UserId, offerId = b.OfferId, name = b.Name, initials = CrewText.Initials(b.Owner), thing = b.Thing, photo = b.PhotoUrl, fits = b.FitsWell, why = b.Why, busy = b.Busy, check = b.CheckTraining }),
        }),
        policy = Board.Policy is null ? null : new { version = Board.Policy.Version, body = Board.Policy.Body, changes = Board.Policy.Changes, published = Board.Policy.Published },
    };

    private static object Ad(ManagerAd a) => new
    {
        id = a.Ad.Id, code = a.Ad.Code, kind = a.Ad.Kind, title = a.Ad.Title, details = a.Ad.Details, place = a.Ad.Place, when = a.Ad.When,
        city = a.Ad.City, cityCode = a.Ad.CityCode, spots = a.Ad.Spots, filled = a.Ad.Filled, open = a.Ad.Open, full = a.Ad.Full, closed = a.Ad.Closed,
        started = a.Ad.StartsAt <= a.Ad.Now, report = a.Report, photo = a.Ad.PhotoUrl, freeAgain = a.FreeAgain,
        applicants = a.Applicants.Select(p => new { id = p.Id, name = p.Name, initials = CrewText.Initials(p.Name), away = p.FromOtherCity, note = p.Note, status = p.Status, hours = p.Hours, items = p.Items, given = HelpGiven.Text(p.Hours, p.Items),
            userId = p.UserId, invite = p.Invite, again = p.InviteAgain, thing = p.Thing }),
    };

    private object Offer(OfferCard o) => new
    {
        id = o.Id, from = o.From, initials = CrewText.Initials(o.From), area = o.Area, kind = o.Kind, what = o.What, times = o.Times, status = o.Status, reason = o.Reason, linkedTo = o.LinkedTo,
        received = o.Received, hours = o.Hours, items = o.Items, given = HelpGiven.Text(o.Hours, o.Items),
        // The times as facts too, so the page can find who is free on a day, with the same rule as FreeTimes.Covers.
        free = o.FreeTimes.Select(t => new { kind = t.Kind, from = t.StartsOn, until = t.EndsOn, days = t.Weekdays, every = t.EveryWeeks, dates = t.Dates.Select(d => d.Day), start = t.FromMinute, end = t.ToMinute }),
        thing = o.Thing is null ? null : Thing(o.Thing),
        // Null when it was sent before the check existed.
        shows = o.Shows,
        ask = o.Ask,
        forAd = o.ForAdId,
    };

    private object Thing(VolunteerThing t) => new
    {
        type = t.Type, amount = t.Type == Statuses.ThingType.Space ? "" : ThingUnits.Words(t.Quantity, t.Unit), give = t.Give, condition = t.Condition, delivery = t.Delivery, driver = t.WithDriver, note = t.Note, photos = t.Photos.Select(p => p.PhotoUrl),
        backBy = t.BackBy is DateOnly back ? FreeTimes.Date(back, Today) : null, late = t.BackBy < Today && t.ReturnedAt is null, returned = t.ReturnedAt is not null,
    };
}
