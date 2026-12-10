using System.Globalization;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>What the dashboard view needs: the figures, the chart already drawn as paths, and a few words worked out for the page.</summary>
public sealed record DashboardView(DashboardPage Page, DateTime Now, bool ViewOnly, bool CanDecide, DashboardChart Chart)
{
    public int OpenMax => Math.Max(1, Page.Categories.Count == 0 ? 1 : Page.Categories.Max(c => c.Reports));

    /// <summary>"6 h overdue", "52 min left" and the badge class that goes with it.</summary>
    public (string Text, string Css) Deadline(AttentionRow row)
    {
        var left = row.DueAt - Now;
        if (left < TimeSpan.Zero)
        {
            var late = -left;
            return (late.TotalHours >= 1 ? $"{(int)late.TotalHours} h overdue" : $"{Math.Max(1, (int)late.TotalMinutes)} min overdue", "sla-badge sla-badge--breach");
        }
        return (left.TotalHours >= 1 ? $"{(int)left.TotalHours} h left" : $"{Math.Max(1, (int)left.TotalMinutes)} min left", "sla-badge sla-badge--risk");
    }

    public static string Ago(DateTime then, DateTime now)
    {
        var span = now - then;
        if (span.TotalMinutes < 60) return $"{Math.Max(1, (int)span.TotalMinutes)} min ago";
        if (span.TotalHours < 48) return $"{(int)span.TotalHours} h ago";
        return $"{(int)span.TotalDays} days ago";
    }
}

/// <summary>The "received and resolved" line chart, drawn on the server so the page needs no chart library.</summary>
public sealed record DashboardChart(string Received, string Resolved, string AreaFill, IReadOnlyList<int> YTicks, IReadOnlyList<(double X, string Label)> XLabels, double PeakX, double PeakY, string Alt)
{
    private const double Left = 36, Right = 628, Top = 12, Bottom = 212;

    public static DashboardChart From(IReadOnlyList<DayCount> days)
    {
        var top = Math.Max(4, days.Count == 0 ? 4 : days.Max(d => Math.Max(d.Received, d.Closed)));
        top = (int)Math.Ceiling(top / 4.0) * 4;
        var step = days.Count > 1 ? (Right - Left) / (days.Count - 1) : 0;
        double X(int i) => Left + step * i;
        double Y(int v) => Bottom - (Bottom - Top) * v / top;

        var received = Curve(days.Select((d, i) => (X(i), Y(d.Received))).ToList());
        var resolved = Curve(days.Select((d, i) => (X(i), Y(d.Closed))).ToList());
        var area = $"{received} L{N(X(days.Count - 1))} {N(Bottom)} L{N(Left)} {N(Bottom)} Z";

        var labelEvery = Math.Max(1, (days.Count - 1) / 4);
        var labels = new List<(double, string)>();
        for (var i = 0; i < days.Count; i += labelEvery) labels.Add((i == 0 ? Left : X(i), days[i].Day.ToString("MMM d", CultureInfo.InvariantCulture)));

        var peakIndex = days.Count == 0 ? 0 : days.Select((d, i) => (d.Received, i)).MaxBy(x => x.Received).i;
        var alt = days.Count == 0
            ? "No reports in this period."
            : $"Line chart of daily reports received and resolved over {days.Count} days. Received peaked at {days[peakIndex].Received} on {days[peakIndex].Day:MMMM d}; {days.Sum(d => d.Closed)} were resolved in total.";
        return new DashboardChart(received, resolved, area, [0, top / 4, top / 2, top * 3 / 4, top], labels, X(peakIndex), days.Count == 0 ? Bottom : Y(days[peakIndex].Received), alt);
    }

    // The same soft curve the sample chart used: each segment leaves and arrives flat.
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

    private static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
}
