using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The manager's volunteer screen. Only a city manager can post, answer and publish; everyone else on the screen only looks.</summary>
public sealed record VolunteersPage(ManagerBoard Board, bool CanChange)
{
    /// <summary>The shape the page script draws from (camelCase in JSON).</summary>
    public object Data => new
    {
        city = Board.CityName,
        canChange = CanChange,
        help = new { people = Board.HelpPeople, hours = Board.HelpHours, jobs = Board.HelpJobs },
        ads = Board.Ads.Select(a => new
        {
            id = a.Ad.Id, code = a.Ad.Code, kind = a.Ad.Kind, title = a.Ad.Title, details = a.Ad.Details, place = a.Ad.Place, when = a.Ad.When,
            city = a.Ad.City, cityCode = a.Ad.CityCode, spots = a.Ad.Spots, filled = a.Ad.Filled, open = a.Ad.Open, full = a.Ad.Full, closed = a.Ad.Closed,
            started = a.Ad.StartsAt <= a.Ad.Now,
            applicants = a.Applicants.Select(p => new { id = p.Id, name = p.Name, away = p.FromOtherCity, note = p.Note, status = p.Status, hours = p.Hours }),
        }),
        offers = Board.Offers.Select(o => new { id = o.Id, from = o.From, area = o.Area, kind = o.Kind, what = o.What, when = o.Availability, status = o.Status, reason = o.Reason, linkedTo = o.LinkedTo }),
        volunteers = Board.Volunteers.Select(v => new { name = v.Name, area = v.Area, signed = v.SignedCurrent }),
        policy = Board.Policy is null ? null : new { version = Board.Policy.Version, body = Board.Policy.Body, changes = Board.Policy.Changes, published = Board.Policy.Published },
    };
}
