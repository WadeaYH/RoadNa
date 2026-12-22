using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Briefings;

/// <summary>One subject of the daily analysis: the page that shows it, who may read it, and what to say while there is no data.</summary>
public sealed record BriefingSection(string Key, string Title, string PageName, string Href, string Empty, string[] Roles);

/// <summary>The six subjects. The roles are the same as the roles of the page that shows the card.</summary>
public static class BriefingSections
{
    public const string Operations = "operations";
    public const string Deadlines = "deadlines";
    public const string Places = "places";
    public const string Money = "money";
    public const string Community = "community";
    public const string Volunteers = "volunteers";

    private const string Manager = Statuses.AppUserRole.Manager;
    private const string Supervisor = Statuses.AppUserRole.Supervisor;
    private const string Reviewer = Statuses.AppUserRole.Reviewer;

    public static readonly IReadOnlyList<BriefingSection> All =
    [
        new(Operations, "Today in the city", "Dashboard", "/admin/dashboard", "The analysis starts with the first report. It will show what waits, what is late and what to do first.", [Supervisor, Manager]),
        new(Deadlines, "Deadlines today", "Deadlines", "/admin/sla-orders", "No crew has a job yet. Late jobs and jobs close to their deadline will be explained here.", [Supervisor, Manager]),
        new(Places, "Where problems gather", "Heat map", "/admin/heatmap", "No reports in the last 30 days. The busiest areas and the most common problems will be explained here.", [Manager]),
        new(Money, "Budget health", "Budget and costs", "/admin/finance", "No budget and no repair costs yet. Spending against the year will be explained here.", [Manager]),
        new(Community, "What residents wait for", "Community votes", "/admin/community", "No proposal yet. Votes and the decisions residents wait for will be explained here.", [Manager]),
        new(Volunteers, "Volunteer help today", "Volunteer work", "/admin/volunteers", "No ads or offers yet. Free places and people who wait for an answer will be explained here.", [Manager, Supervisor, Reviewer]),
    ];

    public static BriefingSection Get(string key) => All.First(s => s.Key == key);

    public static bool CanRead(string? role, string key) => role == Statuses.AppUserRole.Admin || Get(key).Roles.Contains(role);
}
