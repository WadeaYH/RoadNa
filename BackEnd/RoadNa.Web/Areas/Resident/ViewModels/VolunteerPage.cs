using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>The resident's volunteer screen. <see cref="Data"/> is the shape the page script draws from (camelCase in JSON).</summary>
public sealed record VolunteerPage(ResidentBoard Board)
{
    public object Data => new
    {
        name = Board.Name,
        city = Board.CityName,
        cityId = Board.CityId,
        signedVersion = Board.SignedVersion,
        signedOn = Board.SignedOn is DateTime on ? RoadNa.Web.Infrastructure.AmmanTime.ToLocal(on).ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture) : null,
        signedCurrent = Board.SignedCurrent,
        available = Board.Available,
        policy = Board.Policy is null ? null : new { version = Board.Policy.Version, body = Board.Policy.Body, changes = Board.Policy.Changes, published = Board.Policy.Published },
        ads = Board.Ads.Select(a => new
        {
            id = a.Id, code = a.Code, kind = a.Kind, title = a.Title, details = a.Details, place = a.Place, when = a.When,
            city = a.City, cityCode = a.CityCode, cityId = a.CityId, spots = a.Spots, filled = a.Filled, full = a.Full,
        }),
        applications = Board.Applications.Select(a => new { id = a.Id, adId = a.AdId, title = a.Title, kind = a.Kind, city = a.City, place = a.Place, when = a.When, status = a.Status, given = a.Given }),
        offers = Board.Offers.Select(o => new { id = o.Id, kind = o.Kind, what = o.What, when = o.Availability, status = o.Status, reason = o.Reason, given = o.Given }),
        cities = Board.Cities.Select(c => new { id = c.Id, name = c.Name }),
        profile = Board.Profile is not { } p ? null : new
        {
            work = p.CanWork, lend = p.CanLend, skills = p.Skills, days = VolunteerProfileService.Split(p.FreeDays), times = VolunteerProfileService.Split(p.FreeTimes),
            cities = p.Cities.Select(c => c.MunicipalityId),
        },
    };
}
