using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Fleet;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>What the dashboard view needs: the figures, the trends, the drawn charts and the words that go with them.</summary>
public sealed record DashboardView(DashboardPage Page, CityTrends Trends, string CityName, string ViewerName, DateTime Now, string Role,
    VehiclesBoard? Vehicles, DashboardMap Map)
{
    /// <summary>Only the city's manager. The super admin and the supervisor read that the manager decides.</summary>
    public bool CanDecide => CityManagers.DecidesEscalations(Role);
    public bool IsSuperAdmin => Role == Statuses.AppUserRole.Admin;
    public string WhoDecidesNote => CanDecide ? "A supervisor can send you a job that needs a decision: move a crew, give more time or call in help."
        : IsSuperAdmin ? "Supervisors send a job to their city's manager when it needs a decision. You can look, but only the manager answers."
        : "Send a job to the manager from Deadlines when it needs a decision.";

    /// <summary>The crew table shows this many crews; the map has them all.</summary>
    public const int CrewRows = 8;
    /// <summary>The vehicles card shows this many, the ones out of work first; the Vehicles page has them all.</summary>
    public const int VehicleTiles = 6;
    /// <summary>"Due next" looks this many hours ahead (the same as <see cref="DashboardPage.Attention"/>).</summary>
    public const int HoursAhead = 6;
    /// <summary>Places on the deadline line, in % (dashboard.css draws its lines at the same places).</summary>
    public const string LatePlace = "13";
    private const double NowPlace = 34;
    /// <summary>A job due in a few minutes still stands clearly after the "Now" line, never on it. The exact time is written beside it.</summary>
    private const double FirstPlace = 41;

    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    public DashboardChart Chart { get; } = DashboardChart.From(Page.PerDay, Now);
    public DashboardGauge? OnTime { get; } = Page.Figures.OnTimePercent is double p ? DashboardGauge.From(p) : null;

    public string Title => ViewerName.Length == 0 ? AmmanTime.Greeting(Now) : $"{AmmanTime.Greeting(Now)}, {CrewText.FirstName(ViewerName)}";
    public string Today => AmmanTime.ToLocal(Now).ToString("dddd d MMMM yyyy", En);
    public string DecisionsLine => !CanDecide ? "" : Page.Escalations.Count switch { 0 => "No decision is waiting for you.", 1 => "1 decision is waiting for you.", var n => $"{n} decisions are waiting for you." };

    public static string Count(int n, string one, string? many = null) => $"{n:N0} {(n == 1 ? one : many ?? one + "s")}";

    // ---- this week against last week ----

    /// <summary>"8% fewer", "3 more" or "Same as last week"; null when both weeks are empty.</summary>
    public static string? Versus(WeekChange w) => (w.Difference, w.Percent) switch
    {
        (0, _) => w.ThisWeek == 0 ? null : "Same as last week",
        (_, int p) when p != 0 => $"{Math.Abs(p)}% {(w.Difference > 0 ? "more" : "fewer")}",
        _ => $"{Math.Abs(w.Difference)} {(w.Difference > 0 ? "more" : "fewer")}",
    };

    /// <summary>What the comparison means, or why it means little.</summary>
    public string WeekNote => Trends.Received switch
    {
        { ThisWeek: 0, LastWeek: 0 } => "No report came in this week or last week, so there is nothing to compare.",
        { LastWeek: 0 } => "No report came in last week by this time, so there is no percentage.",
        { Percent: null } w => $"Last week had only {Count(w.LastWeek, "report")} by this time, too few for a percentage.",
        _ => "Compared with last week up to the same day and hour.",
    };

    public string CameBackLine => Trends.CameBack.Week.Difference switch
    {
        0 => "this week, the same as last week",
        var d => $"this week, {Math.Abs(d)} {(d > 0 ? "more" : "fewer")} than last week",
    };

    public static string HowItCameBack(ReturnedJob job)
    {
        var sent = job.SentBack switch { 0 => "", 1 => "Sent back once", 2 => "Sent back twice", var n => $"Sent back {n} times" };
        return job.Reopened ? sent.Length == 0 ? "The resident says it is not fixed" : $"{sent}, and the resident says it is not fixed" : sent;
    }

    // ---- crews ----

    public (string Text, string Chip) CrewStatus(CrewToday c)
    {
        var late = c.DueAt < Now;
        return c switch
        {
            { Status: Statuses.WorkOrderStatus.OnWay } => (late ? "On the way, late" : "On the way", late ? "critical" : "validated"),
            { Status: Statuses.WorkOrderStatus.Arrived } => (late ? "On site, late" : "On site", late ? "critical" : "progress"),
            { Status: not null } => (late ? "Working, late" : "Working", late ? "critical" : "progress"),
            { Emergency: true } => (CrewRules.EmergencyLabel, "critical"),
            { Left: > 0 } => ("Not started", "submitted"),
            { Checking: > 0 } => ("Waiting for a check", "check"),
            _ => ("Free", "resolved"),
        };
    }

    // ---- deadlines ----

    public bool IsLate(DateTime due) => due < Now;

    /// <summary>"12 days late", "1 h 10 min late" or "in 2 h 5 min".</summary>
    public string Deadline(DateTime due) => IsLate(due) ? $"{Span(Now - due)} late" : $"in {Span(due - Now)}";

    private static string Span(TimeSpan t) => t.TotalHours switch
    {
        >= 48 => $"{(int)t.TotalDays} days",
        >= 1 => t.Minutes == 0 ? $"{(int)t.TotalHours} h" : $"{(int)t.TotalHours} h {t.Minutes} min",
        _ => $"{Math.Max(1, (int)t.TotalMinutes)} min",
    };

    /// <summary>Where a deadline stands on the line, in %: late jobs before "now", then the hours ahead.</summary>
    public string DuePlace(DateTime due) => IsLate(due) ? LatePlace :
        DashboardChart.N(Math.Clamp(NowPlace + (100 - NowPlace) * (due - Now).TotalHours / HoursAhead, FirstPlace, 100));

    /// <summary>Labels above the line: now, then every two hours.</summary>
    public IEnumerable<(string Place, string Label)> DueHours =>
        Enumerable.Range(0, HoursAhead / 2).Select(i => (DashboardChart.N(NowPlace + (100 - NowPlace) * 2 * i / HoursAhead), i == 0 ? "Now" : $"+{2 * i} h"));

    public static string Ago(DateTime then, DateTime now)
    {
        var span = now - then;
        if (span.TotalMinutes < 60) return $"{Math.Max(1, (int)span.TotalMinutes)} min ago";
        if (span.TotalHours < 48) return $"{(int)span.TotalHours} h ago";
        return $"{(int)span.TotalDays} days ago";
    }

    // ---- bars ----

    /// <summary>The share of the biggest one, for a bar.</summary>
    public static int Share(int value, IEnumerable<int> all) => 100 * value / Math.Max(1, all.DefaultIfEmpty(0).Max());

    /// <summary>The icon of a department, by its trade.</summary>
    public static string DepartmentIcon(string name) => LiveMapService.KindOf(name) switch
    {
        "lighting" => "i-lightbulb", "sanitation" => "i-delete", "parks" => "i-park", "drainage" => "i-water-drop", _ => "i-construction",
    };

    // ---- when people report ----

    public string TimesLine => Trends.Times switch
    {
        { Enough: false } t => $"Only {Count(t.Total, "report")} in 30 days: too few to show a pattern.",
        { Busiest: { } b } => $"Busiest on {b.Day}s from {b.Hours}, with {Count(b.Reports, "report")}.",
        _ => "No single time stands out.",
    };

    /// <summary>How strong a box is coloured: 0 (empty) to 3 (close to the busiest).</summary>
    public int Heat(TimeSlot slot) => slot.Reports == 0 ? 0 : (int)Math.Ceiling(3.0 * slot.Reports / Trends.Times.Slots.Max(s => s.Reports));
}

/// <summary>One day on the chart: its label, its numbers and how far from the top its points are (in %).</summary>
public sealed record ChartDay(string Name, string Short, bool Labelled, int Received, int Fixed, string ReceivedTop, string FixedTop);

/// <summary>"Received and fixed, day by day", drawn on the server so the page needs no chart library. Every day has the middle of its own column.</summary>
public sealed record DashboardChart(string Received, string Fixed, string Area, IReadOnlyList<int> Ticks, IReadOnlyList<ChartDay> Days, bool Empty)
{
    public const int Width = 840, Height = 230;

    public static DashboardChart From(IReadOnlyList<DayCount> days, DateTime now)
    {
        var en = CultureInfo.InvariantCulture;
        var top = (int)Math.Ceiling(Math.Max(4, days.Select(d => Math.Max(d.Received, d.Closed)).DefaultIfEmpty(0).Max()) / 4.0) * 4;
        double X(int i) => Width * (i + .5) / days.Count;
        double Y(int v) => Height * (1 - (double)v / top);
        var today = AmmanTime.ToLocal(now).Date;
        var every = (int)Math.Ceiling(days.Count / 7.0);     // at most seven labels under the chart, the last one is today

        var received = Curve(days.Select((d, i) => (X(i), Y(d.Received))).ToList());
        return new DashboardChart(
            received,
            Curve(days.Select((d, i) => (X(i), Y(d.Closed))).ToList()),
            days.Count == 0 ? "" : $"{received} L{N(X(days.Count - 1))} {Height} L{N(X(0))} {Height} Z",
            [top, top * 3 / 4, top / 2, top / 4, 0],
            days.Select((d, i) => new ChartDay(
                d.Day == today ? $"Today, {d.Day.ToString("d MMMM", en)}, so far" : d.Day.ToString("dddd d MMMM", en),
                d.Day == today ? "Today" : d.Day.ToString(days.Count <= 7 ? "ddd" : "d MMM", en),
                (days.Count - 1 - i) % every == 0, d.Received, d.Closed,
                N(100 * Y(d.Received) / Height), N(100 * Y(d.Closed) / Height))).ToList(),
            days.All(d => d.Received == 0 && d.Closed == 0));
    }

    // A soft curve that leaves and arrives flat, so it never dips under zero between two days.
    private static string Curve(IReadOnlyList<(double X, double Y)> points)
    {
        if (points.Count == 0) return "";
        var path = $"M{N(points[0].X)} {N(points[0].Y)}";
        for (var i = 1; i < points.Count; i++)
        {
            var mid = (points[i - 1].X + points[i].X) / 2;
            path += $" C{N(mid)} {N(points[i - 1].Y)} {N(mid)} {N(points[i].Y)} {N(points[i].X)} {N(points[i].Y)}";
        }
        return path;
    }

    public static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
}

/// <summary>A half circle of small marks; the share of filled marks is the percentage.</summary>
public sealed record DashboardGauge(string Filled, string Rest, string Label)
{
    private const int Marks = 45;

    public static DashboardGauge From(double percent)
    {
        var filled = (int)Math.Round(Marks * Math.Clamp(percent, 0, 100) / 100);
        string Draw(int from, int to) => string.Concat(Enumerable.Range(from, Math.Max(0, to - from)).Select(i =>
        {
            var angle = Math.PI * (1 - i / (Marks - 1.0));
            var (cos, sin) = (Math.Cos(angle), Math.Sin(angle));
            return $"M{DashboardChart.N(120 + 86 * cos)} {DashboardChart.N(124 - 86 * sin)}L{DashboardChart.N(120 + 106 * cos)} {DashboardChart.N(124 - 106 * sin)}";
        }));
        return new(Draw(0, filled), Draw(filled, Marks), $"{percent.ToString("0.#", CultureInfo.InvariantCulture)}%");
    }
}
