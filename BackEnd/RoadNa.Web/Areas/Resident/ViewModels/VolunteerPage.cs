using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>The resident's volunteer screen. <see cref="Data"/> is the shape the page script draws from (camelCase in JSON).</summary>
public sealed record VolunteerPage(ResidentBoard Board)
{
    /// <summary>The check of a thing, for this page and for the page that waits for the answer.</summary>
    public static object? Check(ThingCheckCard? c) => c is null ? null : new
    {
        offerId = c.OfferId, state = c.State, name = c.Name, amount = c.Amount, onlyPicture = c.Private,
        problems = c.Problems.Select(p => new { field = p.Field, why = p.Why, how = p.How }), units = c.Units.Select(u => new { value = u.Value, words = u.Words }),
    };

    public object Data => new
    {
        me = Board.UserId,
        name = Board.Name,
        city = Board.CityName,
        cityId = Board.CityId,
        signedVersion = Board.SignedVersion,
        signedOn = Board.SignedOn is DateTime on ? AmmanTime.Day(on) : null,
        signedCurrent = Board.SignedCurrent,
        available = Board.Available,
        policy = Board.Policy is null ? null : new { version = Board.Policy.Version, body = Board.Policy.Body, changes = Board.Policy.Changes, published = Board.Policy.Published },
        ads = Board.Ads.Select(a => new
        {
            id = a.Id, code = a.Code, kind = a.Kind, title = a.Title, details = a.Details, place = a.Place, when = a.When,
            city = a.City, cityCode = a.CityCode, cityId = a.CityId, spots = a.Spots, filled = a.Filled, full = a.Full, photo = a.PhotoUrl,
        }),
        applications = Board.Applications.Select(a => new { id = a.Id, adId = a.AdId, title = a.Title, kind = a.Kind, city = a.City, place = a.Place, when = a.When, status = a.Status, given = a.Given, withThing = a.WithThing }),
        offers = Board.Offers.Select(o => new
        {
            id = o.Id, kind = o.Kind, what = o.What, times = o.Times, status = o.Status, reason = o.Reason, given = o.Given, received = o.Received,
            free = o.FreeTimes.Select(t => new { id = t.Id, words = t.Words, over = t.Over }),
            thing = o.Thing is not { } t ? null : new
            {
                type = t.Type, quantity = t.Quantity, amount = t.Type == Statuses.ThingType.Space ? null : ThingUnits.Words(t.Quantity, t.Unit), give = t.Give, backBy = t.BackBy, condition = t.Condition, delivery = t.Delivery, driver = t.WithDriver, note = t.Note,
                returned = t.ReturnedAt is not null, photos = t.Photos.Select(p => new { id = p.Id, url = p.PhotoUrl }),
            },
            check = Check(o.Check),
            forAd = o.ForAd is not { } ad ? null : new { title = ad.Title, when = ad.When, place = ad.Place },
        }),
        invites = Board.Invites.Select(i => new
        {
            id = i.Id, adId = i.Ad.Id, kind = i.Ad.Kind, title = i.Ad.Title, details = i.Ad.Details, when = i.Ad.When, place = i.Ad.Place, city = i.Ad.City, cityId = i.Ad.CityId, photo = i.Ad.PhotoUrl,
            state = i.State, free = i.Free, news = i.News, things = i.Things.Select(t => new { id = t.OfferId, name = t.Name, photo = t.PhotoUrl }),
        }),
        asks = Board.Asks.Select(a => new { id = a.Id, title = a.Title, area = a.Area, what = a.What, times = a.Times, state = a.State, given = a.Given }),
        units = Statuses.ThingUnit.All.Select(u => new { value = u, words = ThingUnits.Name(u) }),
        cities = Board.Cities.Select(c => new { id = c.Id, name = c.Name }),
        today = Board.Today,
        times = Board.Times.Select(t => new { id = t.Id, words = t.Words, over = t.Over, days = t.Days, from = t.FromMinute, to = t.ToMinute }),
        fitting = Board.Fitting.Select(f => new { adId = f.AdId, when = f.When.ToString(), helps = f.Helps }),
        profile = Board.Profile is not { } p ? null : new
        {
            work = p.CanWork, lend = p.CanLend, skills = p.Skills, cities = p.Cities.Select(c => c.MunicipalityId),
        },
    };
}
