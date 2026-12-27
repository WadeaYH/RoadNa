using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Finance;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>
/// City mode: the real figures, escalations, deadlines, votes, volunteer ads and budgets of one city, drawn in the
/// building drawers, and its real crews and open reports, drawn on the streets.
/// <see cref="CanAssign"/> is true for the reviewer, who only gives reports to crews; the manager (and the super
/// admin in the manager's place) takes every other action and only watches the crews.
/// </summary>
public sealed record CityPage(
    DashboardPage Dashboard, IReadOnlyList<SlaTarget> Targets, IReadOnlyList<ProposalCard> Proposals,
    ManagerBoard Volunteers, FinanceOverview Finance, string CityName, string ViewerName, bool CanAssign,
    LiveMapData Live, int CityId, DateTime Now, string Center)
{
    public string FirstName => ViewerName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .FirstOrDefault(p => !p.EndsWith('.')) ?? ViewerName;

    public bool CanAct => !CanAssign;

    /// <summary>Where "Classic" goes: the screen this role starts its day on.</summary>
    public string ClassicHome => CanAssign ? "/admin/review-assign" : "/admin/dashboard";

    /// <summary>"Good morning" until noon, Jordan time, then afternoon and evening.</summary>
    public string Greeting => AmmanTime.Greeting(Now);

    private CityFigures F => Dashboard.Figures;

    public string OpenText => Dashboard.OpenIncidents.ToString("N0");
    public string ResponseText => F.AverageFixHours is double h ? $"{h:0.#} h" : "No fixes yet";
    public string SlaText => F.OnTimePercent is double p ? $"{p:0.#}%" : "No jobs yet";
    public string RatingText => Dashboard.Ratings.Average is double r ? $"{r:0.0} / 5" : "No ratings yet";
    public int Escalated => Dashboard.Escalations.Count;

    /// <summary>The three lines of the briefing card, from the same figures: a bold lead and the rest of the sentence.</summary>
    public IReadOnlyList<(string Lead, string Text)> Briefing
    {
        get
        {
            var got = Dashboard.ReceivedLast24Hours;
            var waiting = F.ToReview + F.Waiting;
            return
            [
                ($"{got} {Plural(got, "report")}", $"arrived in the last day; {waiting} {(waiting == 1 ? "waits" : "wait")} for review or a crew."),
                (F.OverdueJobs > 0 ? $"{F.OverdueJobs} {Plural(F.OverdueJobs, "job")} {(F.OverdueJobs == 1 ? "is" : "are")} late" : "No job is late",
                    $"· {F.TeamsBusy} {Plural(F.TeamsBusy, "crew")} busy, {F.TeamsFree} free."),
                Escalated > 0
                    ? ($"{Escalated} {Plural(Escalated, "escalation")}", $"{(Escalated == 1 ? "waits" : "wait")} at City Hall: {Dashboard.Escalations[0].Title}.")
                    : ("Nothing is escalated", "to you right now."),
            ];
        }
    }

    private static string Plural(int n, string word) => n == 1 ? word : word + "s";

    /// <summary>Everything the script needs, as JSON in #city-db.</summary>
    public object Data => new
    {
        canAct = CanAct,
        canAssign = CanAssign,
        role = CanAssign ? Statuses.AppUserRole.Reviewer : Statuses.AppUserRole.Manager,
        cityId = CityId,
        center = Center.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)),   // for the real sun over the 3D city
        live = new { crews = Live.Crews, reports = Live.Reports },
        now = Now,
        kpi = new { open = OpenText, response = ResponseText, sla = SlaText, rating = RatingText },
        figures = new
        {
            F.ToReview, F.Waiting, F.InProgress, F.ToCheck, F.ClosedLast30Days, F.OverdueJobs, F.TeamsFree, F.TeamsBusy,
            received24 = Dashboard.ReceivedLast24Hours, ratings = Dashboard.Ratings.Count,
        },
        escalations = Dashboard.Escalations.Select(e => new
        {
            id = e.Id, code = e.Code, title = e.Title, reference = e.Reference, quote = e.Reason,
            who = e.RaisedByName, minutes = (int)Math.Max(0, (Now - e.RaisedAt).TotalMinutes),
        }),
        // Open jobs that are late or due within 6 hours, the most late first.
        orders = Dashboard.Attention.Select(o => new
        {
            id = o.WorkOrderId, code = o.Code, reference = o.Reference, title = o.Title, area = o.Area ?? "", crew = o.Owner,
            priority = o.Priority, dueAt = o.DueAt, due = Due(o.DueAt), late = o.DueAt < Now,
        }),
        targets = Targets.OrderBy(t => Array.IndexOf(PriorityOrder, t.Priority))
            .Select(t => new { priority = t.Priority, respond = Hours(t.RespondHours), fix = Hours(t.FixHours) }),
        hotspots = Dashboard.Hotspots.Select(h => new { name = h.AreaName ?? "No area", reports = h.Reports }),
        days = Dashboard.Days,
        // The reviewer has no Community Centre, Volunteer Centre or Treasury, so their data is not sent.
        proposals = Proposals.Where(_ => CanAct).Select(p => new
        {
            id = p.Id, q = p.Question, state = p.State.ToString().ToLowerInvariant(), votes = p.TotalVotes,   // no number while it is open, and never for a cancelled one
            ended = p.End is null ? null : new { on = AmmanTime.ToLocal(p.End.At).ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture), reason = p.End.Reason },
            closes = AmmanTime.ToLocal(p.ClosesAt).ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture),
            results = p.Choices.Select(c => new { label = c.Label, pct = c.Votes is null ? (int?)null : CommunityText.Percent(c.Votes, p.TotalVotes) }),
            decision = p.Decision is null ? null : new { choice = DecisionText(p.Decision.Choice), message = p.Decision.Message },
        }),
        volunteers = new
        {
            ready = Volunteers.VolunteersReady,
            hours = Volunteers.HelpHours, people = Volunteers.HelpPeople,
            newOffers = Volunteers.Offers.Count(o => o.Status == Statuses.VolunteerOfferStatus.New),
            // The newest four of one city, open or finished.
            ads = Volunteers.Ads.Concat(Volunteers.Past.Items).DistinctBy(a => a.Ad.Id).OrderByDescending(a => a.Ad.StartsAt).ToList() is var recent
                && recent.Count > 0 ? recent.Where(a => CanAct && a.Ad.CityId == recent[0].Ad.CityId).Take(4)
                .Select(a => new { title = a.Ad.Title, when = a.Ad.When, filled = a.Ad.Filled, spots = a.Ad.Spots, open = a.Ad.Open, full = a.Ad.Full }) : [],
        },
        finance = new
        {
            year = Finance.Year,
            departments = Finance.Departments.Where(_ => CanAct).Select(d => new { id = d.Id, name = d.Name, budget = d.Budget, spent = d.Spent }),
        },
    };

    private static readonly string[] PriorityOrder = [Statuses.ReportPriority.Critical, Statuses.ReportPriority.High, Statuses.ReportPriority.Medium, Statuses.ReportPriority.Low];

    private static string Hours(short h) => h % 24 == 0 && h >= 24 ? $"{h / 24} day{(h == 24 ? "" : "s")}" : $"{h} h";

    private static string DecisionText(string choice) => choice switch
    {
        Statuses.ProposalDecisionChoice.GoAhead => "Go ahead",
        Statuses.ProposalDecisionChoice.NotNow => "Not now",
        Statuses.ProposalDecisionChoice.ChangePlan => "Change the plan",
        _ => choice,
    };

    /// <summary>"Today, 3:00 pm" or "12 Dec, 2:00 pm", Jordan time.</summary>
    private string Due(DateTime dueAt)
    {
        var text = AmmanTime.Label(dueAt, Now);
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }
}
