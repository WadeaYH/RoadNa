using RoadNa.Web.Infrastructure;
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
            work = v.CanWork, lend = v.CanLend, skills = v.Skills, days = v.Days, times = v.Times }),
        policy = Board.Policy is null ? null : new { version = Board.Policy.Version, body = Board.Policy.Body, changes = Board.Policy.Changes, published = Board.Policy.Published },
    };

    private static object Ad(ManagerAd a) => new
    {
        id = a.Ad.Id, code = a.Ad.Code, kind = a.Ad.Kind, title = a.Ad.Title, details = a.Ad.Details, place = a.Ad.Place, when = a.Ad.When,
        city = a.Ad.City, cityCode = a.Ad.CityCode, spots = a.Ad.Spots, filled = a.Ad.Filled, open = a.Ad.Open, full = a.Ad.Full, closed = a.Ad.Closed,
        started = a.Ad.StartsAt <= a.Ad.Now, report = a.Report,
        applicants = a.Applicants.Select(p => new { id = p.Id, name = p.Name, initials = CrewText.Initials(p.Name), away = p.FromOtherCity, note = p.Note, status = p.Status, hours = p.Hours, items = p.Items, given = HelpGiven.Text(p.Hours, p.Items) }),
    };

    private static object Offer(OfferCard o) => new
    {
        id = o.Id, from = o.From, initials = CrewText.Initials(o.From), area = o.Area, kind = o.Kind, what = o.What, when = o.Availability, status = o.Status, reason = o.Reason, linkedTo = o.LinkedTo,
        received = o.Received, hours = o.Hours, items = o.Items, given = HelpGiven.Text(o.Hours, o.Items),
    };
}
